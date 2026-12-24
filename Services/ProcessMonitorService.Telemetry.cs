using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using ZenithOptimizer.Models;

namespace ZenithOptimizer.Services
{
    public partial class ProcessMonitorService
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetSystemTimes(out System.Runtime.InteropServices.ComTypes.FILETIME idle, out System.Runtime.InteropServices.ComTypes.FILETIME kernel, out System.Runtime.InteropServices.ComTypes.FILETIME user);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", SetLastError = true)] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        private const uint GW_OWNER = 4;

        private struct CompiledProcName { public char[] LowerChars; public int Hash; public GameProfile Profile; }

        private static readonly object _ntQueryLock = new object();
        private static IntPtr _ntProcBuf = IntPtr.Zero;
        private static int _ntProcBufSize;
        private static readonly HashSet<string> ExcludedUserAppNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "explorer", "ZenithOptimizer", "ZenithTests", "ShellExperienceHost", "SearchHost", "ApplicationFrameHost", "Taskmgr", "TextInputHost" };

        private long _prevIdleTime, _prevTotalTime;
        private bool _hasCpuSample, _hasRamSample, _cachedHags, _cachedGameMode, _cachedGameDvr, _hasLongProfileNames;
        private double _smoothedCpuUsage, _cachedCpuUsage, _smoothedRamUsedGb, _smoothedRamPercent;
        private string _cachedPowerPlan;
        private int _telemetryTickCount, _idleScanTick, _profilesVersion = 1, _cachedProfileVersion, _cachedProfileCount = -1;
        private uint _lastFgPid;
        private ulong _profileLenMask;
        private readonly SystemTelemetry _reusableTelemetry = new SystemTelemetry();
        private readonly Dictionary<string, GameProfile> _profileLookup = new Dictionary<string, GameProfile>(StringComparer.OrdinalIgnoreCase);
        private readonly List<CompiledProcName> _compiledProfiles = new List<CompiledProcName>(32);
        private readonly char[] _scanCharBuf = new char[260];

        private static int HashLowerChars(char[] buf, int len)
        {
            unchecked
            {
                int hash = (int)2166136261;
                for (int i = 0; i < len; i++) { char c = buf[i]; if (c >= 'A' && c <= 'Z') c = (char)(c + 32); hash = (hash ^ c) * 16777619; }
                return hash;
            }
        }

        private void AddCompiledEntry(string name, GameProfile profile)
        {
            char[] lower = name.ToLowerInvariant().ToCharArray();
            _compiledProfiles.Add(new CompiledProcName { LowerChars = lower, Hash = HashLowerChars(lower, lower.Length), Profile = profile });
            if (lower.Length < 64) _profileLenMask |= (1UL << lower.Length); else _hasLongProfileNames = true;
        }

        private void EnsureProfileLookupCurrent()
        {
            if (Volatile.Read(ref _profilesVersion) == _cachedProfileVersion && _profiles.Count == _cachedProfileCount && _profileLookup.Count > 0) return;
            lock (_stateLock)
            {
                int ver = Volatile.Read(ref _profilesVersion);
                if (ver == _cachedProfileVersion && _profiles.Count == _cachedProfileCount && _profileLookup.Count > 0) return;
                _profileLookup.Clear(); _compiledProfiles.Clear(); _profileLenMask = 0; _hasLongProfileNames = false;
                for (int i = 0; i < _profiles.Count; i++)
                {
                    var p = _profiles[i];
                    if (p == null || p.ProcessNames == null) continue;
                    for (int j = 0; j < p.ProcessNames.Count; j++)
                    {
                        string pn = MemoryPurgeService.StripExeSuffix(p.ProcessNames[j]);
                        if (string.IsNullOrEmpty(pn)) continue;
                        if (!_profileLookup.ContainsKey(pn)) { _profileLookup[pn] = p; AddCompiledEntry(pn, p); }
                        string exe = pn + ".exe";
                        if (!_profileLookup.ContainsKey(exe)) { _profileLookup[exe] = p; AddCompiledEntry(exe, p); }
                    }
                }
                _cachedProfileVersion = ver; _cachedProfileCount = _profiles.Count;
            }
        }

        private GameProfile MatchCompiledBuffer(int charLen, GameProfile filter)
        {
            int h = HashLowerChars(_scanCharBuf, charLen);
            for (int i = 0; i < _compiledProfiles.Count; i++)
            {
                CompiledProcName cpn = _compiledProfiles[i];
                if (cpn.Hash != h || cpn.LowerChars.Length != charLen || (filter != null && !ReferenceEquals(cpn.Profile, filter))) continue;
                bool eq = true;
                for (int k = 0; k < charLen; k++) { char c = _scanCharBuf[k]; if (c >= 'A' && c <= 'Z') c = (char)(c + 32); if (c != cpn.LowerChars[k]) { eq = false; break; } }
                if (eq) return cpn.Profile;
            }
            return null;
        }

        private bool TryFindMatchingProfileFast(GameProfile filter, out GameProfile matchedProfile, out uint matchedPid)
        {
            matchedProfile = null; matchedPid = 0;
            int imgOff = IntPtr.Size == 8 ? 64 : 60, pidOff = IntPtr.Size == 8 ? 80 : 68;
            lock (_ntQueryLock)
            {
                if (!MemoryPurgeService.QueryNtProcessBuffer(ref _ntProcBuf, ref _ntProcBufSize))
                {
                    GameProfile fb = null; uint fp = 0;
                    MemoryPurgeService.EnumerateProcesses((pid, name) => { GameProfile c; if (_profileLookup.TryGetValue(name, out c) && (filter == null || ReferenceEquals(c, filter))) { fb = c; fp = pid; return false; } return true; });
                    matchedProfile = fb; matchedPid = fp; return fb != null;
                }
                int off = 0;
                while (true)
                {
                    IntPtr ptr = IntPtr.Add(_ntProcBuf, off);
                    int next = Marshal.ReadInt32(ptr, 0), len = ((ushort)Marshal.ReadInt16(ptr, 56)) >> 1;
                    if (len > 0 && len < 260 && (_hasLongProfileNames || (len < 64 && (_profileLenMask & (1UL << len)) != 0)))
                    {
                        IntPtr img = Marshal.ReadIntPtr(ptr, imgOff);
                        if (img != IntPtr.Zero)
                        {
                            Marshal.Copy(img, _scanCharBuf, 0, len);
                            GameProfile hit = MatchCompiledBuffer(len, filter);
                            if (hit != null) { long pid = Marshal.ReadIntPtr(ptr, pidOff).ToInt64(); if (pid > 4) { matchedProfile = hit; matchedPid = (uint)pid; return true; } }
                        }
                    }
                    if (next <= 0) break;
                    off += next;
                }
            }
            return false;
        }

        private bool TryFindRunningProcessForProfile(GameProfile profile, out Process matchedProcess)
        {
            matchedProcess = null;
            if (profile == null || profile.ProcessNames == null || profile.ProcessNames.Count == 0) return false;
            EnsureProfileLookupCurrent();
            GameProfile found; uint pid;
            return TryFindMatchingProfileFast(profile, out found, out pid) && TryOpenLiveProcess(pid, out matchedProcess);
        }

        private bool TryFindAnyRunningProfile(out GameProfile matchedProfile, out Process matchedProcess)
        {
            matchedProfile = null; matchedProcess = null;
            EnsureProfileLookupCurrent();
            if (_compiledProfiles.Count == 0) return false;

            IntPtr fg = GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                uint fgPid; GetWindowThreadProcessId(fg, out fgPid);
                if (fgPid > 4 && fgPid != _lastFgPid)
                {
                    _lastFgPid = fgPid;
                    string fgName = MemoryPurgeService.QueryProcessNameByPid(fgPid);
                    GameProfile hit;
                    if (!string.IsNullOrEmpty(fgName) && _profileLookup.TryGetValue(fgName, out hit) && TryOpenLiveProcess(fgPid, out matchedProcess)) { matchedProfile = hit; return true; }
                }
            }
            if ((_idleScanTick++) > 0 && ((_idleScanTick - 1) % 8) != 0) return false;

            GameProfile found; uint pid;
            if (TryFindMatchingProfileFast(null, out found, out pid) && found != null && TryOpenLiveProcess(pid, out matchedProcess)) { matchedProfile = found; return true; }
            return false;
        }

        private static bool TryOpenLiveProcess(uint pid, out Process liveProcess)
        {
            liveProcess = null;
            if (pid == 0) return false;
            try { Process p = Process.GetProcessById((int)pid); if (!p.HasExited) { liveProcess = p; return true; } p.Dispose(); }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return false;
        }

        public List<RunningAppInfo> GetRunningUserApplications()
        {
            var list = new List<RunningAppInfo>();
            var seen = new HashSet<uint>();
            var buf = new StringBuilder(256);
            try
            {
                EnumWindows((hWnd, lp) =>
                {
                    try
                    {
                        if (!IsWindowVisible(hWnd) || GetWindow(hWnd, GW_OWNER) != IntPtr.Zero) return true;
                        int len = GetWindowTextLength(hWnd); if (len <= 0) return true;
                        uint pid; GetWindowThreadProcessId(hWnd, out pid);
                        if (pid <= 4 || !seen.Add(pid)) return true;
                        buf.Clear(); if (buf.Capacity < len + 1) buf.EnsureCapacity(len + 1);
                        GetWindowText(hWnd, buf, buf.Capacity);
                        string title = buf.ToString().Trim();
                        if (string.IsNullOrEmpty(title)) return true;
                        string pName = MemoryPurgeService.QueryProcessNameByPid(pid);
                        if (!string.IsNullOrEmpty(pName) && !ExcludedUserAppNames.Contains(pName))
                            list.Add(new RunningAppInfo { ProcessName = pName, WindowTitle = title, ProcessId = (int)pid });
                    }
                    catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    return true;
                }, IntPtr.Zero);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return list;
        }

        private void CollectTelemetry()
        {
            if (Volatile.Read(ref _isDisposed) != 0) return;
            double cpu = GetCpuUsageFast();
            var handler = TelemetryUpdated;
            if (handler == null) return;

            var t = _reusableTelemetry;
            t.CpuUsagePercent = cpu; t.CpuName = _systemTweaks.GetCpuName(); t.GpuName = _systemTweaks.GetGpuName();
            double tot, free, used, pct;
            _memoryService.GetMemoryMetrics(out tot, out free, out used, out pct);
            if (!_hasRamSample) { _smoothedRamUsedGb = used; _smoothedRamPercent = pct; _hasRamSample = true; }
            else { double a = Math.Abs(pct - _smoothedRamPercent) >= 5.0 ? 0.65 : 0.35; _smoothedRamUsedGb = _smoothedRamUsedGb * (1 - a) + used * a; _smoothedRamPercent = _smoothedRamPercent * (1 - a) + pct * a; }

            double dispUsed = Math.Min(tot, Math.Round(_smoothedRamUsedGb, 1));
            t.TotalRamGb = tot; t.UsedRamGb = dispUsed; t.FreeRamGb = Math.Round(Math.Max(0.0, tot - dispUsed), 1);
            t.RamUsagePercent = Math.Round(_smoothedRamPercent, 0);
            t.CurrentTimerResolutionMs = _timerEngine.GetCurrentResolutionMs();

            if (_cachedPowerPlan == null || (++_telemetryTickCount) % 6 == 0)
            {
                _cachedPowerPlan = _powerService.GetActiveSchemeName();
                _cachedHags = _systemTweaks.GetHagsStatus().IndexOf("Active", StringComparison.OrdinalIgnoreCase) >= 0;
                _cachedGameMode = _systemTweaks.IsWindowsGameModeEnabled();
                _cachedGameDvr = _systemTweaks.IsGameDvrDisabled();
            }
            t.ActivePowerPlanName = _cachedPowerPlan; t.IsHagsActive = _cachedHags; t.IsGameModeActive = _cachedGameMode; t.IsGameDvrDisabled = _cachedGameDvr;

            GameProfile ap; bool preArmed;
            lock (_stateLock) { ap = _activeProfile; preArmed = _activeProfile != null && _activeProcess == null; }
            t.ActiveGameName = ap != null ? (preArmed ? (ap.Name + " (Pre-Armed)") : ap.Name) : "None (Monitoring Active)";
            t.IsGameRunning = ap != null;
            handler(t);
        }

        public void TriggerTelemetryRefresh() { _cachedPowerPlan = null; CollectTelemetry(); }

        private double GetCpuUsageFast()
        {
            try
            {
                System.Runtime.InteropServices.ComTypes.FILETIME idleFt, kernFt, userFt;
                if (GetSystemTimes(out idleFt, out kernFt, out userFt))
                {
                    long idle = ((long)idleFt.dwHighDateTime << 32) | (uint)idleFt.dwLowDateTime;
                    long total = (((long)kernFt.dwHighDateTime << 32) | (uint)kernFt.dwLowDateTime) + (((long)userFt.dwHighDateTime << 32) | (uint)userFt.dwLowDateTime);
                    if (_prevTotalTime != 0 && total > _prevTotalTime)
                    {
                        double raw = Math.Max(0.0, Math.Min(100.0, (double)((total - _prevTotalTime) - (idle - _prevIdleTime)) * 100.0 / (total - _prevTotalTime)));
                        _smoothedCpuUsage = _hasCpuSample ? (_smoothedCpuUsage * 0.65 + raw * 0.35) : raw;
                        _hasCpuSample = true; _cachedCpuUsage = Math.Round(_smoothedCpuUsage, 1);
                    }
                    _prevIdleTime = idle; _prevTotalTime = total;
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return _cachedCpuUsage;
        }
    }
}
