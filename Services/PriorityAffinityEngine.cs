using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ZenithOptimizer.Services
{
    public class PriorityAffinityEngine
    {
        private const uint PROCESS_SET_INFORMATION = 0x0200;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const int ProcessMemoryPriorityClass = 0;
        private const uint MEMORY_PRIORITY_NORMAL = 5;
        private const int ProcessPowerThrottlingClass = 4;
        private const uint PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1;
        private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORY_PRIORITY_INFORMATION
        {
            public uint MemoryPriority;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_POWER_THROTTLING_STATE
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr hProcess, int processInformationClass, ref PROCESS_POWER_THROTTLING_STATE processInformation, uint processInformationSize);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr hProcess, int processInformationClass, ref MEMORY_PRIORITY_INFORMATION processInformation, uint processInformationSize);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessInformation(IntPtr hProcess, int processInformationClass, ref MEMORY_PRIORITY_INFORMATION processInformation, uint processInformationSize);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessPriorityBoost(IntPtr hProcess, bool bDisablePriorityBoost);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessPriorityBoost(IntPtr hProcess, out bool pDisablePriorityBoost);

        private static readonly uint PowerThrottlingStateSize = (uint)Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE));
        private static readonly uint MemoryPriorityInfoSize = (uint)Marshal.SizeOf(typeof(MEMORY_PRIORITY_INFORMATION));

        private struct ThrottledProcessState
        {
            public string ProcessName;
            public ProcessPriorityClass OriginalPriority;
        }

        private readonly object _stateLock = new object();
        private readonly Dictionary<int, ProcessPriorityClass> _originalPriorities = new Dictionary<int, ProcessPriorityClass>();
        private readonly Dictionary<int, IntPtr> _originalAffinities = new Dictionary<int, IntPtr>();
        private readonly Dictionary<int, bool> _originalPriorityBoostDisabled = new Dictionary<int, bool>();
        private readonly Dictionary<int, uint> _originalMemoryPriorities = new Dictionary<int, uint>();
        private readonly HashSet<int> _powerThrottlingDisabledPids = new HashSet<int>();
        private readonly Dictionary<int, ThrottledProcessState> _throttledProcesses = new Dictionary<int, ThrottledProcessState>();
        private readonly List<KeyValuePair<int, string>> _matchedThrottleBuffer = new List<KeyValuePair<int, string>>(16);

        private static readonly HashSet<string> BackgroundAppsToThrottle = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "msedge", "firefox", "brave", "opera",
            "Discord", "Spotify", "steamwebhelper", "EpicGamesLauncher", "RiotClientServices", "slack", "teams"
        };

        private static readonly HashSet<string> RiotLauncherOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "RiotClientServices"
        };

        public bool OptimizeGameProcess(Process process, bool enablePCores, bool enableHighPriority)
        {
            if (process == null) return false;

            try
            {
                bool hasExited = false;
                try { hasExited = process.HasExited; }
                catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] HasExited error: " + exDiag.Message); }
                if (hasExited) return false;

                int pid = process.Id;
                string pName = string.Empty;
                try { pName = process.ProcessName ?? string.Empty; }
                catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] ProcessName error: " + exDiag.Message); }

                bool isEmulator = pName.IndexOf("hd-player", StringComparison.OrdinalIgnoreCase) >= 0
                    || pName.IndexOf("bluestacks", StringComparison.OrdinalIgnoreCase) >= 0
                    || pName.IndexOf("bstksvc", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isValorant = pName.IndexOf("valorant", StringComparison.OrdinalIgnoreCase) >= 0;

                // 1. Save original states under lock if not already saved
                lock (_stateLock)
                {
                    if (!_originalPriorities.ContainsKey(pid))
                    {
                        try { _originalPriorities[pid] = process.PriorityClass; }
                        catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Save priority error: " + exDiag.Message); }
                    }
                    if (!_originalAffinities.ContainsKey(pid))
                    {
                        try { _originalAffinities[pid] = process.ProcessorAffinity; }
                        catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Save affinity error: " + exDiag.Message); }
                    }
                }

                // 2. Disable Windows EcoQoS/Efficiency Mode & enable dynamic priority boost for ALL active games
                //    via least-privilege OpenProcess (anti-cheat safe; safely no-ops on elevated processes).
                ApplyPowerAndPriorityBoost(pid);

                if (isEmulator)
                {
                    // Emulators need AboveNormal (not High) and unrestricted cores for vCPUs, DWM, and audio
                    try
                    {
                        if (process.PriorityClass != ProcessPriorityClass.AboveNormal)
                            process.PriorityClass = ProcessPriorityClass.AboveNormal;
                    }
                    catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Emulator priority error: " + exDiag.Message); }
                    return true;
                }

                if (isValorant)
                {
                    // AboveNormal avoids Vanguard (VAN 1067) and csrss/dwm raw-input starvation
                    try
                    {
                        if (process.PriorityClass != ProcessPriorityClass.AboveNormal)
                            process.PriorityClass = ProcessPriorityClass.AboveNormal;
                    }
                    catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Valorant priority error: " + exDiag.Message); }

                    ThrottleNamedProcesses(RiotLauncherOnly, pid);
                    return true;
                }

                if (enableHighPriority)
                {
                    try
                    {
                        if (process.PriorityClass != ProcessPriorityClass.High)
                            process.PriorityClass = ProcessPriorityClass.High;
                    }
                    catch (Exception exOuter)
                    {
                        Debug.WriteLine("[PriorityAffinity] High priority fallback: " + exOuter.Message);
                        try { process.PriorityClass = ProcessPriorityClass.AboveNormal; }
                        catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] AboveNormal fallback error: " + exDiag.Message); }
                    }
                }

                // 3. Performance Core Affinity (high-core desktops >= 12 threads)
                if (enablePCores)
                {
                    try
                    {
                        int logicalCount = Environment.ProcessorCount;
                        if (logicalCount >= 12)
                        {
                            long affinityMask = 0;
                            for (int i = 0; i < 8 && i < logicalCount; i++) affinityMask |= (1L << i);
                            if (affinityMask != 0) process.ProcessorAffinity = new IntPtr(affinityMask);
                        }
                    }
                    catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Affinity set error: " + exDiag.Message); }
                }

                return true;
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[PriorityAffinity] OptimizeGameProcess error: " + exDiag.Message);
                return false;
            }
        }

        public bool ApplyPowerAndPriorityBoost(int pid)
        {
            if (pid <= 4) return false;

            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
                if (hProc == IntPtr.Zero) return false;

                bool origDisabled;
                if (GetProcessPriorityBoost(hProc, out origDisabled))
                {
                    lock (_stateLock)
                    {
                        if (!_originalPriorityBoostDisabled.ContainsKey(pid))
                            _originalPriorityBoostDisabled[pid] = origDisabled;
                    }
                }

                // bDisablePriorityBoost = false enables Windows dynamic priority boost for responsive game threads
                bool boostOk = SetProcessPriorityBoost(hProc, false);

                // ControlMask = EXECUTION_SPEED, StateMask = 0 disables EcoQoS/Efficiency Mode for full P-core turbo
                bool throttleOk = false;
                try
                {
                    var state = new PROCESS_POWER_THROTTLING_STATE
                    {
                        Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                        ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                        StateMask = 0
                    };
                    throttleOk = SetProcessInformation(hProc, ProcessPowerThrottlingClass, ref state, PowerThrottlingStateSize);
                    if (throttleOk)
                    {
                        lock (_stateLock) { _powerThrottlingDisabledPids.Add(pid); }
                    }
                }
                catch (Exception exThrottle)
                {
                    Debug.WriteLine("[PriorityAffinity] SetProcessInformation(PowerThrottling) error: " + exThrottle.Message);
                }

                // Pin MEMORY_PRIORITY_NORMAL (5) so Windows Memory Manager keeps active game pages hot in RAM
                bool memPrioOk = false;
                try
                {
                    var origMem = new MEMORY_PRIORITY_INFORMATION();
                    if (GetProcessInformation(hProc, ProcessMemoryPriorityClass, ref origMem, MemoryPriorityInfoSize))
                    {
                        lock (_stateLock)
                        {
                            if (!_originalMemoryPriorities.ContainsKey(pid))
                                _originalMemoryPriorities[pid] = origMem.MemoryPriority;
                        }
                    }
                    var memInfo = new MEMORY_PRIORITY_INFORMATION { MemoryPriority = MEMORY_PRIORITY_NORMAL };
                    memPrioOk = SetProcessInformation(hProc, ProcessMemoryPriorityClass, ref memInfo, MemoryPriorityInfoSize);
                }
                catch (Exception exMem)
                {
                    Debug.WriteLine("[PriorityAffinity] SetProcessInformation(MemoryPriority) error: " + exMem.Message);
                }

                return boostOk || throttleOk || memPrioOk;
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[PriorityAffinity] ApplyPowerAndPriorityBoost error: " + exDiag.Message);
                return false;
            }
            finally
            {
                if (hProc != IntPtr.Zero) CloseHandle(hProc);
            }
        }

        private void RestorePowerAndPriorityBoost(int pid, bool hasBoostOrig, bool origDisableBoost, bool hadThrottleDisabled, bool hasMemOrig, uint origMemPrio)
        {
            bool restoreMem = hasMemOrig && origMemPrio > 0 && origMemPrio != MEMORY_PRIORITY_NORMAL;
            if (pid <= 4 || (!hasBoostOrig && !hadThrottleDisabled && !restoreMem)) return;

            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
                if (hProc == IntPtr.Zero) return;

                if (hasBoostOrig) SetProcessPriorityBoost(hProc, origDisableBoost);

                if (hadThrottleDisabled)
                {
                    try
                    {
                        var state = new PROCESS_POWER_THROTTLING_STATE { Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION, ControlMask = 0, StateMask = 0 };
                        SetProcessInformation(hProc, ProcessPowerThrottlingClass, ref state, PowerThrottlingStateSize);
                    }
                    catch (Exception exThrottle) { Debug.WriteLine("[PriorityAffinity] Restore PowerThrottling error: " + exThrottle.Message); }
                }

                if (restoreMem)
                {
                    try
                    {
                        var memInfo = new MEMORY_PRIORITY_INFORMATION { MemoryPriority = origMemPrio };
                        SetProcessInformation(hProc, ProcessMemoryPriorityClass, ref memInfo, MemoryPriorityInfoSize);
                    }
                    catch (Exception exMem) { Debug.WriteLine("[PriorityAffinity] Restore MemoryPriority error: " + exMem.Message); }
                }
            }
            catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] RestorePowerAndPriorityBoost error: " + exDiag.Message); }
            finally { if (hProc != IntPtr.Zero) CloseHandle(hProc); }
        }

        public void CleanupProcessState(int pid)
        {
            if (pid <= 0) return;
            lock (_stateLock)
            {
                _originalPriorities.Remove(pid);
                _originalAffinities.Remove(pid);
                _originalPriorityBoostDisabled.Remove(pid);
                _originalMemoryPriorities.Remove(pid);
                _powerThrottlingDisabledPids.Remove(pid);
            }
        }

        public void RestoreGameProcess(Process process)
        {
            if (process == null) return;

            int pid = 0;
            try
            {
                pid = process.Id;
                bool hasExited = false;
                try { hasExited = process.HasExited; }
                catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Restore HasExited error: " + exDiag.Message); hasExited = true; }

                ProcessPriorityClass origPriority;
                bool hasPriority;
                IntPtr origAffinity;
                bool hasAffinity;
                bool origDisableBoost;
                bool hasBoostOrig;
                bool hadThrottleDisabled;
                uint origMemPrio;
                bool hasMemOrig;

                lock (_stateLock)
                {
                    hasPriority = _originalPriorities.TryGetValue(pid, out origPriority);
                    if (hasPriority) _originalPriorities.Remove(pid);

                    hasAffinity = _originalAffinities.TryGetValue(pid, out origAffinity);
                    if (hasAffinity) _originalAffinities.Remove(pid);

                    hasBoostOrig = _originalPriorityBoostDisabled.TryGetValue(pid, out origDisableBoost);
                    if (hasBoostOrig) _originalPriorityBoostDisabled.Remove(pid);

                    hasMemOrig = _originalMemoryPriorities.TryGetValue(pid, out origMemPrio);
                    if (hasMemOrig) _originalMemoryPriorities.Remove(pid);

                    hadThrottleDisabled = _powerThrottlingDisabledPids.Remove(pid);
                }

                if (hasExited) return;

                RestorePowerAndPriorityBoost(pid, hasBoostOrig, origDisableBoost, hadThrottleDisabled, hasMemOrig, origMemPrio);

                if (hasPriority)
                {
                    try { process.PriorityClass = origPriority; }
                    catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Restore priority error: " + exDiag.Message); }
                }

                if (hasAffinity)
                {
                    try { process.ProcessorAffinity = origAffinity; }
                    catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Restore affinity error: " + exDiag.Message); }
                }
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[PriorityAffinity] RestoreGameProcess error: " + exDiag.Message);
                if (pid > 0) CleanupProcessState(pid);
            }
        }

        private void ThrottleNamedProcesses(HashSet<string> targetNames, int excludePid)
        {
            var matched = new List<KeyValuePair<int, string>>();
            lock (_stateLock)
            {
                _matchedThrottleBuffer.Clear();
                int selfPid = (int)MemoryPurgeService.CurrentProcessId;

                MemoryPurgeService.EnumerateProcesses((pid, procName) =>
                {
                    int ipid = (int)pid;
                    if (ipid != selfPid && ipid != excludePid && targetNames.Contains(procName))
                    {
                        _matchedThrottleBuffer.Add(new KeyValuePair<int, string>(ipid, procName));
                    }
                    return true;
                });
                matched.AddRange(_matchedThrottleBuffer);
                _matchedThrottleBuffer.Clear();
            }

            for (int i = 0; i < matched.Count; i++)
            {
                int pid = matched[i].Key;
                string expectedName = matched[i].Value;

                lock (_stateLock)
                {
                    if (_throttledProcesses.ContainsKey(pid)) continue;
                }

                try
                {
                    using (Process p = Process.GetProcessById(pid))
                    {
                        if (p.HasExited || !string.Equals(p.ProcessName, expectedName, StringComparison.OrdinalIgnoreCase))
                            continue;

                        ProcessPriorityClass currentPriority = p.PriorityClass;
                        if (currentPriority == ProcessPriorityClass.BelowNormal || currentPriority == ProcessPriorityClass.Idle)
                            continue;

                        p.PriorityClass = ProcessPriorityClass.BelowNormal;
                        lock (_stateLock)
                        {
                            if (!_throttledProcesses.ContainsKey(pid))
                            {
                                _throttledProcesses[pid] = new ThrottledProcessState
                                {
                                    ProcessName = expectedName,
                                    OriginalPriority = currentPriority
                                };
                            }
                        }
                    }
                }
                catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Throttle PID error: " + exDiag.Message); }
            }
        }

        public void ThrottleBackgroundApps(bool throttle)
        {
            if (throttle)
            {
                ThrottleNamedProcesses(BackgroundAppsToThrottle, 0);
                return;
            }

            List<KeyValuePair<int, ThrottledProcessState>> toRestore;
            lock (_stateLock)
            {
                if (_throttledProcesses.Count == 0) return;
                toRestore = new List<KeyValuePair<int, ThrottledProcessState>>(_throttledProcesses);
                _throttledProcesses.Clear();
            }

            for (int i = 0; i < toRestore.Count; i++)
            {
                int pid = toRestore[i].Key;
                ThrottledProcessState state = toRestore[i].Value;
                try
                {
                    using (Process p = Process.GetProcessById(pid))
                    {
                        if (!p.HasExited && string.Equals(p.ProcessName, state.ProcessName, StringComparison.OrdinalIgnoreCase))
                        {
                            p.PriorityClass = state.OriginalPriority;
                        }
                    }
                }
                catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Restore throttled PID error: " + exDiag.Message); }
            }
        }

        internal void RestoreAudioEnginePriority()
        {
            MemoryPurgeService.EnumerateProcesses((pid, procName) =>
            {
                if (!string.Equals(procName, "audiodg", StringComparison.OrdinalIgnoreCase)) return true;
                try
                {
                    using (Process p = Process.GetProcessById((int)pid))
                    {
                        if (!p.HasExited && (p.PriorityClass == ProcessPriorityClass.AboveNormal || p.PriorityClass == ProcessPriorityClass.High))
                        {
                            p.PriorityClass = ProcessPriorityClass.Normal;
                        }
                    }
                }
                catch (Exception exDiag) { Debug.WriteLine("[PriorityAffinity] Restore audiodg error: " + exDiag.Message); }
                return true;
            });
        }
    }
}
