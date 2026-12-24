using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ZenithOptimizer.Services
{
    public class PriorityAffinityEngine
    {
        private const uint PROCESS_SET_INFORMATION = 0x200, PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const int ProcessMemoryPriorityClass = 0, ProcessPowerThrottlingClass = 4;
        private const uint MEMORY_PRIORITY_NORMAL = 5, PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1, PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;

        [StructLayout(LayoutKind.Sequential)] private struct MEMORY_PRIORITY_INFORMATION { public uint MemoryPriority; }
        [StructLayout(LayoutKind.Sequential)] private struct PROCESS_POWER_THROTTLING_STATE { public uint Version, ControlMask, StateMask; }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr hObject);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetProcessInformation(IntPtr hProcess, int cls, ref PROCESS_POWER_THROTTLING_STATE info, uint size);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetProcessInformation(IntPtr hProcess, int cls, ref MEMORY_PRIORITY_INFORMATION info, uint size);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessInformation(IntPtr hProcess, int cls, ref MEMORY_PRIORITY_INFORMATION info, uint size);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetProcessPriorityBoost(IntPtr hProcess, bool bDisablePriorityBoost);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetProcessPriorityBoost(IntPtr hProcess, out bool pDisablePriorityBoost);

        private static readonly uint PowerThrottlingStateSize = (uint)Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE));
        private static readonly uint MemoryPriorityInfoSize = (uint)Marshal.SizeOf(typeof(MEMORY_PRIORITY_INFORMATION));

        private struct ThrottledProcessState { public string ProcessName; public ProcessPriorityClass OriginalPriority; }

        private readonly object _stateLock = new object();
        private readonly Dictionary<int, ProcessPriorityClass> _originalPriorities = new Dictionary<int, ProcessPriorityClass>();
        private readonly Dictionary<int, IntPtr> _originalAffinities = new Dictionary<int, IntPtr>();
        private readonly Dictionary<int, bool> _originalPriorityBoostDisabled = new Dictionary<int, bool>();
        private readonly Dictionary<int, uint> _originalMemoryPriorities = new Dictionary<int, uint>();
        private readonly HashSet<int> _powerThrottlingDisabledPids = new HashSet<int>();
        private readonly Dictionary<int, ThrottledProcessState> _throttledProcesses = new Dictionary<int, ThrottledProcessState>();
        private readonly List<KeyValuePair<int, string>> _matchedThrottleBuffer = new List<KeyValuePair<int, string>>(16);

        private static readonly HashSet<string> BackgroundAppsToThrottle = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "chrome", "msedge", "firefox", "brave", "opera", "Discord", "Spotify", "steamwebhelper", "EpicGamesLauncher", "RiotClientServices", "slack", "teams" };
        private static readonly HashSet<string> RiotLauncherOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "RiotClientServices" };

        public bool OptimizeGameProcess(Process process, bool enablePCores, bool enableHighPriority)
        {
            if (process == null) return false;
            try
            {
                try { if (process.HasExited) return false; } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                int pid = process.Id;
                string pName = "";
                try { pName = process.ProcessName ?? ""; } catch (Exception ex) { Debug.WriteLine(ex.Message); }

                bool isEmu = pName.IndexOf("hd-player", StringComparison.OrdinalIgnoreCase) >= 0 || pName.IndexOf("bluestacks", StringComparison.OrdinalIgnoreCase) >= 0 || pName.IndexOf("bstksvc", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isValo = pName.IndexOf("valorant", StringComparison.OrdinalIgnoreCase) >= 0;

                lock (_stateLock)
                {
                    if (!_originalPriorities.ContainsKey(pid)) try { _originalPriorities[pid] = process.PriorityClass; } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    if (!_originalAffinities.ContainsKey(pid)) try { _originalAffinities[pid] = process.ProcessorAffinity; } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                }

                ApplyPowerAndPriorityBoost(pid);

                if (isEmu || isValo)
                {
                    try { if (process.PriorityClass != ProcessPriorityClass.AboveNormal) process.PriorityClass = ProcessPriorityClass.AboveNormal; }
                    catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    if (isValo) ThrottleNamedProcesses(RiotLauncherOnly, pid);
                    return true;
                }

                if (enableHighPriority)
                {
                    try { if (process.PriorityClass != ProcessPriorityClass.High) process.PriorityClass = ProcessPriorityClass.High; }
                    catch (Exception) { try { process.PriorityClass = ProcessPriorityClass.AboveNormal; } catch (Exception ex) { Debug.WriteLine(ex.Message); } }
                }

                if (enablePCores && Environment.ProcessorCount >= 12)
                {
                    try
                    {
                        long mask = 0;
                        for (int i = 0; i < 8 && i < Environment.ProcessorCount; i++) mask |= (1L << i);
                        if (mask != 0) process.ProcessorAffinity = new IntPtr(mask);
                    }
                    catch (Exception ex) { Debug.WriteLine(ex.Message); }
                }
                return true;
            }
            catch (Exception ex) { Debug.WriteLine("[PriorityAffinity] Optimize: " + ex.Message); return false; }
        }

        public bool ApplyPowerAndPriorityBoost(int pid)
        {
            if (pid <= 4) return false;
            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
                if (hProc == IntPtr.Zero) return false;

                bool origDis;
                if (GetProcessPriorityBoost(hProc, out origDis))
                    lock (_stateLock) if (!_originalPriorityBoostDisabled.ContainsKey(pid)) _originalPriorityBoostDisabled[pid] = origDis;

                bool boostOk = SetProcessPriorityBoost(hProc, false);
                bool throttleOk = false, memOk = false;
                try
                {
                    var st = new PROCESS_POWER_THROTTLING_STATE { Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION, ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED, StateMask = 0 };
                    throttleOk = SetProcessInformation(hProc, ProcessPowerThrottlingClass, ref st, PowerThrottlingStateSize);
                    if (throttleOk) lock (_stateLock) _powerThrottlingDisabledPids.Add(pid);
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }

                try
                {
                    var origMem = new MEMORY_PRIORITY_INFORMATION();
                    if (GetProcessInformation(hProc, ProcessMemoryPriorityClass, ref origMem, MemoryPriorityInfoSize))
                        lock (_stateLock) if (!_originalMemoryPriorities.ContainsKey(pid)) _originalMemoryPriorities[pid] = origMem.MemoryPriority;
                    var memInfo = new MEMORY_PRIORITY_INFORMATION { MemoryPriority = MEMORY_PRIORITY_NORMAL };
                    memOk = SetProcessInformation(hProc, ProcessMemoryPriorityClass, ref memInfo, MemoryPriorityInfoSize);
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }

                return boostOk || throttleOk || memOk;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
            finally { if (hProc != IntPtr.Zero) CloseHandle(hProc); }
        }

        private void RestorePowerAndPriorityBoost(int pid, bool hasBoost, bool origDisBoost, bool hadThrottle, bool hasMem, uint origMem)
        {
            bool restoreMem = hasMem && origMem > 0 && origMem != MEMORY_PRIORITY_NORMAL;
            if (pid <= 4 || (!hasBoost && !hadThrottle && !restoreMem)) return;
            IntPtr h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (h == IntPtr.Zero) return;
            try
            {
                if (hasBoost) SetProcessPriorityBoost(h, origDisBoost);
                if (hadThrottle) { var st = new PROCESS_POWER_THROTTLING_STATE { Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION }; SetProcessInformation(h, ProcessPowerThrottlingClass, ref st, PowerThrottlingStateSize); }
                if (restoreMem) { var mi = new MEMORY_PRIORITY_INFORMATION { MemoryPriority = origMem }; SetProcessInformation(h, ProcessMemoryPriorityClass, ref mi, MemoryPriorityInfoSize); }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            finally { CloseHandle(h); }
        }

        public void CleanupProcessState(int pid)
        {
            if (pid <= 0) return;
            lock (_stateLock) { _originalPriorities.Remove(pid); _originalAffinities.Remove(pid); _originalPriorityBoostDisabled.Remove(pid); _originalMemoryPriorities.Remove(pid); _powerThrottlingDisabledPids.Remove(pid); }
        }

        public void RestoreGameProcess(Process process)
        {
            if (process == null) return;
            int pid = 0;
            try
            {
                pid = process.Id;
                bool exited = false;
                try { exited = process.HasExited; } catch (Exception) { exited = true; }

                ProcessPriorityClass origPrio; IntPtr origAff; bool origBoost; uint origMem;
                bool hasPrio, hasAff, hasBoost, hadThrottle, hasMem;
                lock (_stateLock)
                {
                    hasPrio = _originalPriorities.TryGetValue(pid, out origPrio); _originalPriorities.Remove(pid);
                    hasAff = _originalAffinities.TryGetValue(pid, out origAff); _originalAffinities.Remove(pid);
                    hasBoost = _originalPriorityBoostDisabled.TryGetValue(pid, out origBoost); _originalPriorityBoostDisabled.Remove(pid);
                    hasMem = _originalMemoryPriorities.TryGetValue(pid, out origMem); _originalMemoryPriorities.Remove(pid);
                    hadThrottle = _powerThrottlingDisabledPids.Remove(pid);
                }
                if (exited) return;
                RestorePowerAndPriorityBoost(pid, hasBoost, origBoost, hadThrottle, hasMem, origMem);
                if (hasPrio) try { process.PriorityClass = origPrio; } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                if (hasAff) try { process.ProcessorAffinity = origAff; } catch (Exception ex) { Debug.WriteLine(ex.Message); }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); if (pid > 0) CleanupProcessState(pid); }
        }

        private void ThrottleNamedProcesses(HashSet<string> targetNames, int excludePid)
        {
            var matched = new List<KeyValuePair<int, string>>();
            lock (_stateLock)
            {
                _matchedThrottleBuffer.Clear();
                int selfPid = (int)MemoryPurgeService.CurrentProcessId;
                MemoryPurgeService.EnumerateProcesses((pid, name) =>
                {
                    int ipid = (int)pid;
                    if (ipid != selfPid && ipid != excludePid && targetNames.Contains(name)) _matchedThrottleBuffer.Add(new KeyValuePair<int, string>(ipid, name));
                    return true;
                });
                matched.AddRange(_matchedThrottleBuffer);
                _matchedThrottleBuffer.Clear();
            }

            foreach (var kv in matched)
            {
                lock (_stateLock) if (_throttledProcesses.ContainsKey(kv.Key)) continue;
                try
                {
                    using (Process p = Process.GetProcessById(kv.Key))
                    {
                        if (p.HasExited || !string.Equals(p.ProcessName, kv.Value, StringComparison.OrdinalIgnoreCase)) continue;
                        ProcessPriorityClass cur = p.PriorityClass;
                        if (cur == ProcessPriorityClass.BelowNormal || cur == ProcessPriorityClass.Idle) continue;
                        p.PriorityClass = ProcessPriorityClass.BelowNormal;
                        lock (_stateLock) if (!_throttledProcesses.ContainsKey(kv.Key)) _throttledProcesses[kv.Key] = new ThrottledProcessState { ProcessName = kv.Value, OriginalPriority = cur };
                    }
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
            }
        }

        public void ThrottleBackgroundApps(bool throttle)
        {
            if (throttle) { ThrottleNamedProcesses(BackgroundAppsToThrottle, 0); return; }
            List<KeyValuePair<int, ThrottledProcessState>> toRestore;
            lock (_stateLock) { if (_throttledProcesses.Count == 0) return; toRestore = new List<KeyValuePair<int, ThrottledProcessState>>(_throttledProcesses); _throttledProcesses.Clear(); }
            foreach (var kv in toRestore)
            {
                try { using (Process p = Process.GetProcessById(kv.Key)) if (!p.HasExited && string.Equals(p.ProcessName, kv.Value.ProcessName, StringComparison.OrdinalIgnoreCase)) p.PriorityClass = kv.Value.OriginalPriority; }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
            }
        }

        internal void RestoreAudioEnginePriority()
        {
            MemoryPurgeService.EnumerateProcesses((pid, name) =>
            {
                if (!string.Equals(name, "audiodg", StringComparison.OrdinalIgnoreCase)) return true;
                try { using (Process p = Process.GetProcessById((int)pid)) if (!p.HasExited && (p.PriorityClass == ProcessPriorityClass.AboveNormal || p.PriorityClass == ProcessPriorityClass.High)) p.PriorityClass = ProcessPriorityClass.Normal; }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
                return true;
            });
        }
    }
}
