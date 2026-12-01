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
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out System.Runtime.InteropServices.ComTypes.FILETIME idleTime, out System.Runtime.InteropServices.ComTypes.FILETIME kernelTime, out System.Runtime.InteropServices.ComTypes.FILETIME userTime);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", SetLastError = true)] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        private const uint GW_OWNER = 4;

        private struct CompiledProcName
        {
            public char[] LowerChars;
            public int Hash;
            public GameProfile Profile;
        }

        private static readonly object _ntQueryLock = new object();
        private static IntPtr _ntProcBuf = IntPtr.Zero;
        private static int _ntProcBufSize = 0;

        private static readonly HashSet<string> ExcludedUserAppNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "explorer", "ZenithOptimizer", "ZenithTests",
            "ShellExperienceHost", "SearchHost", "ApplicationFrameHost", "Taskmgr", "TextInputHost"
        };

        // Smoothed CPU & RAM EMA telemetry state
        private long _prevIdleTime = 0;
        private long _prevTotalTime = 0;
        private bool _hasCpuSample = false;
        private double _smoothedCpuUsage = 0.0;
        private double _cachedCpuUsage = 0.0;

        private bool _hasRamSample = false;
        private double _smoothedRamUsedGb = 0.0;
        private double _smoothedRamPercent = 0.0;

        private string _cachedPowerPlan = null;
        private bool _cachedHags = false;
        private bool _cachedGameMode = false;
        private bool _cachedGameDvr = false;
        private int _telemetryTickCount = 0;
        private uint _lastFgPid = 0;
        private int _idleScanTick = 0;
        private readonly SystemTelemetry _reusableTelemetry = new SystemTelemetry();

        // Cached process-name (with and without .exe) -> GameProfile map for zero-allocation O(1) scans
        private readonly Dictionary<string, GameProfile> _profileLookup = new Dictionary<string, GameProfile>(StringComparer.OrdinalIgnoreCase);
        private readonly List<CompiledProcName> _compiledProfiles = new List<CompiledProcName>(32);
        private readonly char[] _scanCharBuf = new char[260];
        private ulong _profileLenMask = 0;
        private bool _hasLongProfileNames = false;
        private int _profilesVersion = 1;
        private int _cachedProfileVersion = 0;
        private int _cachedProfileCount = -1;

        private static int HashLowerChars(char[] buf, int len)
        {
            unchecked
            {
                int hash = (int)2166136261;
                for (int i = 0; i < len; i++)
                {
                    char c = buf[i];
                    if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
                    hash = (hash ^ c) * 16777619;
                }
                return hash;
            }
        }

        private void AddCompiledEntry(string name, GameProfile profile)
        {
            char[] lower = name.ToLowerInvariant().ToCharArray();
            _compiledProfiles.Add(new CompiledProcName { LowerChars = lower, Hash = HashLowerChars(lower, lower.Length), Profile = profile });
            if (lower.Length < 64) _profileLenMask |= (1UL << lower.Length);
            else _hasLongProfileNames = true;
        }

        private void EnsureProfileLookupCurrent()
        {
            if (Volatile.Read(ref _profilesVersion) == _cachedProfileVersion && _profiles.Count == _cachedProfileCount && _profileLookup.Count > 0)
                return;

            lock (_stateLock)
            {
                int version = Volatile.Read(ref _profilesVersion);
                if (version == _cachedProfileVersion && _profiles.Count == _cachedProfileCount && _profileLookup.Count > 0)
                    return;

                _profileLookup.Clear();
                _compiledProfiles.Clear();
                _profileLenMask = 0;
                _hasLongProfileNames = false;
                for (int i = 0; i < _profiles.Count; i++)
                {
                    var profile = _profiles[i];
                    if (profile == null || profile.ProcessNames == null) continue;
                    for (int j = 0; j < profile.ProcessNames.Count; j++)
                    {
                        string procName = MemoryPurgeService.StripExeSuffix(profile.ProcessNames[j]);
                        if (string.IsNullOrEmpty(procName)) continue;
                        if (!_profileLookup.ContainsKey(procName)) { _profileLookup[procName] = profile; AddCompiledEntry(procName, profile); }
                        string withExe = procName + ".exe";
                        if (!_profileLookup.ContainsKey(withExe)) { _profileLookup[withExe] = profile; AddCompiledEntry(withExe, profile); }
                    }
                }
                _cachedProfileVersion = version;
                _cachedProfileCount = _profiles.Count;
            }
        }

        private GameProfile MatchCompiledBuffer(int charLen, GameProfile filterProfile)
        {
            int h = HashLowerChars(_scanCharBuf, charLen);
            int count = _compiledProfiles.Count;
            for (int i = 0; i < count; i++)
            {
                CompiledProcName cpn = _compiledProfiles[i];
                if (cpn.Hash != h || cpn.LowerChars.Length != charLen) continue;
                if (filterProfile != null && !ReferenceEquals(cpn.Profile, filterProfile)) continue;
                bool eq = true;
                for (int k = 0; k < charLen; k++)
                {
                    char c = _scanCharBuf[k];
                    if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
                    if (c != cpn.LowerChars[k]) { eq = false; break; }
                }
                if (eq) return cpn.Profile;
            }
            return null;
        }

        private bool TryFindMatchingProfileFast(GameProfile filterProfile, out GameProfile matchedProfile, out uint matchedPid)
        {
            matchedProfile = null;
            matchedPid = 0;
            int imgBufOff = (IntPtr.Size == 8) ? 64 : 60;
            int pidOff = (IntPtr.Size == 8) ? 80 : 68;

            lock (_ntQueryLock)
            {
                if (!MemoryPurgeService.QueryNtProcessBuffer(ref _ntProcBuf, ref _ntProcBufSize))
                {
                    GameProfile fbFound = null;
                    uint fbPid = 0;
                    MemoryPurgeService.EnumerateProcesses((pid, procName) =>
                    {
                        GameProfile cand;
                        if (_profileLookup.TryGetValue(procName, out cand) && (filterProfile == null || ReferenceEquals(cand, filterProfile)))
                        {
                            fbFound = cand; fbPid = pid; return false;
                        }
                        return true;
                    });
                    matchedProfile = fbFound;
                    matchedPid = fbPid;
                    return fbFound != null;
                }

                int offset = 0;
                while (true)
                {
                    IntPtr entryPtr = IntPtr.Add(_ntProcBuf, offset);
                    int nextOffset = Marshal.ReadInt32(entryPtr, 0);
                    int charLen = ((ushort)Marshal.ReadInt16(entryPtr, 56)) >> 1;

                    if (charLen > 0 && charLen < 260 && (_hasLongProfileNames || (charLen < 64 && (_profileLenMask & (1UL << charLen)) != 0)))
                    {
                        IntPtr imgBuf = Marshal.ReadIntPtr(entryPtr, imgBufOff);
                        if (imgBuf != IntPtr.Zero)
                        {
                            Marshal.Copy(imgBuf, _scanCharBuf, 0, charLen);
                            GameProfile hit = MatchCompiledBuffer(charLen, filterProfile);
                            if (hit != null)
                            {
                                long pid = Marshal.ReadIntPtr(entryPtr, pidOff).ToInt64();
                                if (pid > 4) { matchedProfile = hit; matchedPid = (uint)pid; return true; }
                            }
                        }
                    }
                    if (nextOffset <= 0) break;
                    offset += nextOffset;
                }
            }
            return false;
        }

        private bool TryFindRunningProcessForProfile(GameProfile profile, out Process matchedProcess)
        {
            matchedProcess = null;
            if (profile == null || profile.ProcessNames == null || profile.ProcessNames.Count == 0) return false;
            EnsureProfileLookupCurrent();
            GameProfile found;
            uint matchedPid;
            return TryFindMatchingProfileFast(profile, out found, out matchedPid) && TryOpenLiveProcess(matchedPid, out matchedProcess);
        }

        private bool TryFindAnyRunningProfile(out GameProfile matchedProfile, out Process matchedProcess)
        {
            matchedProfile = null;
            matchedProcess = null;
            EnsureProfileLookupCurrent();
            if (_compiledProfiles.Count == 0) return false;

            // Fast path (~0.005-0.03ms): inspect foreground window PID first and skip full kernel snapshot on unchanged idle ticks
            IntPtr fgWnd = GetForegroundWindow();
            if (fgWnd != IntPtr.Zero)
            {
                uint fgPid;
                GetWindowThreadProcessId(fgWnd, out fgPid);
                if (fgPid > 4 && fgPid != _lastFgPid)
                {
                    _lastFgPid = fgPid;
                    string fgName = MemoryPurgeService.QueryProcessNameByPid(fgPid);
                    GameProfile fgHit;
                    if (!string.IsNullOrEmpty(fgName) && _profileLookup.TryGetValue(fgName, out fgHit) && TryOpenLiveProcess(fgPid, out matchedProcess))
                    {
                        matchedProfile = fgHit;
                        return true;
                    }
                }
            }
            int scanTick = _idleScanTick++;
            if (scanTick > 0 && (scanTick % 8) != 0) return false;

            GameProfile found;
            uint matchedPid;
            if (TryFindMatchingProfileFast(null, out found, out matchedPid) && found != null && TryOpenLiveProcess(matchedPid, out matchedProcess))
            {
                matchedProfile = found;
                return true;
            }
            return false;
        }

        private static bool TryOpenLiveProcess(uint pid, out Process liveProcess)
        {
            liveProcess = null;
            if (pid == 0) return false;
            try
            {
                Process p = Process.GetProcessById((int)pid);
                if (!p.HasExited) { liveProcess = p; return true; }
                p.Dispose();
            }
            catch (Exception ex) { Debug.WriteLine("[ProcessMonitor.Telemetry] Open matched PID error: " + ex.Message); }
            return false;
        }

        public List<RunningAppInfo> GetRunningUserApplications()
        {
            var list = new List<RunningAppInfo>();
            var seenPids = new HashSet<uint>();
            var titleBuf = new StringBuilder(256);

            try
            {
                EnumWindows((hWnd, lParam) =>
                {
                    try
                    {
                        if (!IsWindowVisible(hWnd) || GetWindow(hWnd, GW_OWNER) != IntPtr.Zero) return true;
                        int textLen = GetWindowTextLength(hWnd);
                        if (textLen <= 0) return true;

                        uint pid;
                        GetWindowThreadProcessId(hWnd, out pid);
                        if (pid <= 4 || !seenPids.Add(pid)) return true;

                        titleBuf.Clear();
                        if (titleBuf.Capacity < textLen + 1) titleBuf.EnsureCapacity(textLen + 1);
                        GetWindowText(hWnd, titleBuf, titleBuf.Capacity);
                        string title = titleBuf.ToString().Trim();
                        if (string.IsNullOrEmpty(title)) return true;

                        string pName = MemoryPurgeService.QueryProcessNameByPid(pid);
                        if (!string.IsNullOrEmpty(pName) && !ExcludedUserAppNames.Contains(pName))
                            list.Add(new RunningAppInfo { ProcessName = pName, WindowTitle = title, ProcessId = (int)pid });
                    }
                    catch (Exception ex) { Debug.WriteLine("[ProcessMonitor.Telemetry] Window inspect error: " + ex.Message); }
                    return true;
                }, IntPtr.Zero);
            }
            catch (Exception ex) { Debug.WriteLine("[ProcessMonitor.Telemetry] GetRunningUserApplications error: " + ex.Message); }
            return list;
        }

        private void CollectTelemetry()
        {
            if (Volatile.Read(ref _isDisposed) != 0) return;
            double cpuUsage = GetCpuUsageFast();
            var handler = TelemetryUpdated;
            if (handler == null) return;

            SystemTelemetry telem = _reusableTelemetry;
            telem.CpuUsagePercent = cpuUsage;
            telem.CpuName = _systemTweaks.GetCpuName();
            telem.GpuName = _systemTweaks.GetGpuName();

            double rawTotalGb, rawFreeGb, rawUsedGb, rawUsedPct;
            _memoryService.GetMemoryMetrics(out rawTotalGb, out rawFreeGb, out rawUsedGb, out rawUsedPct);
            if (!_hasRamSample)
            {
                _smoothedRamUsedGb = rawUsedGb;
                _smoothedRamPercent = rawUsedPct;
                _hasRamSample = true;
            }
            else
            {
                double ramAlpha = Math.Abs(rawUsedPct - _smoothedRamPercent) >= 5.0 ? 0.65 : 0.35;
                _smoothedRamUsedGb = (_smoothedRamUsedGb * (1.0 - ramAlpha)) + (rawUsedGb * ramAlpha);
                _smoothedRamPercent = (_smoothedRamPercent * (1.0 - ramAlpha)) + (rawUsedPct * ramAlpha);
            }

            double displayUsedGb = Math.Min(rawTotalGb, Math.Round(_smoothedRamUsedGb, 1));
            telem.TotalRamGb = rawTotalGb;
            telem.UsedRamGb = displayUsedGb;
            telem.FreeRamGb = Math.Round(Math.Max(0.0, rawTotalGb - displayUsedGb), 1);
            telem.RamUsagePercent = Math.Round(_smoothedRamPercent, 0);
            telem.CurrentTimerResolutionMs = _timerEngine.GetCurrentResolutionMs();

            _telemetryTickCount++;
            if (_cachedPowerPlan == null || _telemetryTickCount % 6 == 0)
            {
                _cachedPowerPlan = _powerService.GetActiveSchemeName();
                _cachedHags = _systemTweaks.GetHagsStatus().IndexOf("Active", StringComparison.OrdinalIgnoreCase) >= 0;
                _cachedGameMode = _systemTweaks.IsWindowsGameModeEnabled();
                _cachedGameDvr = _systemTweaks.IsGameDvrDisabled();
            }
            telem.ActivePowerPlanName = _cachedPowerPlan;
            telem.IsHagsActive = _cachedHags;
            telem.IsGameModeActive = _cachedGameMode;
            telem.IsGameDvrDisabled = _cachedGameDvr;

            GameProfile activeProfile;
            bool isPreArmed;
            lock (_stateLock) { activeProfile = _activeProfile; isPreArmed = (_activeProfile != null && _activeProcess == null); }

            telem.ActiveGameName = activeProfile != null ? (isPreArmed ? (activeProfile.Name + " (Pre-Armed)") : activeProfile.Name) : "None (Monitoring Active)";
            telem.IsGameRunning = (activeProfile != null);
            handler(telem);
        }

        public void TriggerTelemetryRefresh() { _cachedPowerPlan = null; CollectTelemetry(); }

        private double GetCpuUsageFast()
        {
            try
            {
                System.Runtime.InteropServices.ComTypes.FILETIME idleTime, kernelTime, userTime;
                if (GetSystemTimes(out idleTime, out kernelTime, out userTime))
                {
                    long idle = FileTimeToLong(idleTime);
                    long total = FileTimeToLong(kernelTime) + FileTimeToLong(userTime);
                    if (_prevTotalTime != 0)
                    {
                        long totalDiff = total - _prevTotalTime;
                        long idleDiff = idle - _prevIdleTime;
                        if (totalDiff > 0)
                        {
                            double rawUsage = Math.Max(0.0, Math.Min(100.0, (double)(totalDiff - idleDiff) * 100.0 / totalDiff));
                            if (!_hasCpuSample) { _smoothedCpuUsage = rawUsage; _hasCpuSample = true; }
                            else _smoothedCpuUsage = (_smoothedCpuUsage * 0.65) + (rawUsage * 0.35);
                            _cachedCpuUsage = Math.Round(_smoothedCpuUsage, 1);
                        }
                    }
                    _prevIdleTime = idle;
                    _prevTotalTime = total;
                }
            }
            catch (Exception ex) { Debug.WriteLine("[ProcessMonitor.Telemetry] GetCpuUsageFast error: " + ex.Message); }
            return _cachedCpuUsage;
        }

        private static long FileTimeToLong(System.Runtime.InteropServices.ComTypes.FILETIME ft)
        {
            return ((long)ft.dwHighDateTime << 32) | (uint)ft.dwLowDateTime;
        }
    }
}
