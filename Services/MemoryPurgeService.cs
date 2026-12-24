using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text;

namespace ZenithOptimizer.Services
{
    public class MemoryPurgeService
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public class MEMORYSTATUSEX
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
            public MEMORYSTATUSEX() { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)); }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX_NATIVE { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_MEMORY_COUNTERS { public uint cb, PageFaultCount; public UIntPtr PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage, QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PROCESSENTRY32W { public uint dwSize, cntUsage, th32ProcessID; public IntPtr th32DefaultHeapID; public uint th32ModuleID, cntThreads, th32ParentProcessID; public int pcPriClassBase; public uint dwFlags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile; }

        [StructLayout(LayoutKind.Sequential)] private struct LUID { public uint LowPart; public int HighPart; }
        [StructLayout(LayoutKind.Sequential)] private struct LUID_AND_ATTRIBUTES { public LUID Luid; public uint Attributes; }
        [StructLayout(LayoutKind.Sequential)] private struct TOKEN_PRIVILEGES { public uint PrivilegeCount; public LUID_AND_ATTRIBUTES Privileges; }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] public static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);
        [DllImport("kernel32.dll", EntryPoint = "GlobalMemoryStatusEx", SetLastError = true)] private static extern bool GlobalMemoryStatusExNative(ref MEMORYSTATUSEX_NATIVE lpBuffer);
        [DllImport("psapi.dll", EntryPoint = "EmptyWorkingSet")] private static extern int EmptyWorkingSetRaw(IntPtr hwProc);
        [DllImport("psapi.dll", SetLastError = true)] private static extern bool GetProcessMemoryInfo(IntPtr hProcess, out PROCESS_MEMORY_COUNTERS counters, uint size);
        [DllImport("kernel32.dll", SetLastError = true)] public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMin, IntPtr dwMax);
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint GetProcessId(IntPtr Process);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", SetLastError = true)] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("ntdll.dll")] private static extern int NtSetSystemInformation(int SystemInformationClass, IntPtr SystemInformation, int SystemInformationLength);
        [DllImport("ntdll.dll")] private static extern int NtQuerySystemInformation(int SystemInformationClass, IntPtr SystemInformation, int SystemInformationLength, out int ReturnLength);
        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)] private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, ref IntPtr TokenHandle);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)] private static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, ref LUID lpLuid);
        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)] private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAll, ref TOKEN_PRIVILEGES NewState, uint BufferLength, IntPtr PrevState, IntPtr ReturnLength);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr hObject);

        private const int SystemMemoryListInformation = 80, MemoryPurgeStandbyList = 4, MemoryPurgeLowPriorityStandbyList = 5, SE_PRIVILEGE_ENABLED = 2;
        private const uint TOKEN_ADJUST_PRIVILEGES = 0x20, TOKEN_QUERY = 0x08, PROCESS_SET_QUOTA = 0x100, PROCESS_QUERY_LIMITED_INFORMATION = 0x1000, TH32CS_SNAPPROCESS = 0x2;
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);
        internal static readonly uint CurrentProcessId = GetCurrentProcessId();
        private static readonly uint ProcessEntry32Size = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W));
        private static readonly uint MemStatusNativeSize = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX_NATIVE));
        private static readonly uint ProcMemCountersSize = (uint)Marshal.SizeOf(typeof(PROCESS_MEMORY_COUNTERS));

        private static readonly MemoryPurgeService _sharedInstance = new MemoryPurgeService();
        private static readonly object _privLock = new object();
        private static bool _privilegesAttempted;
        private static int _purgeRunning;
        [ThreadStatic] private static StringBuilder _tlsPathBuf;

        private static readonly string[] ProtectedGameAndSystemNames =
        {
            "hd-player", "bluestacks", "bstksvc", "hd-adb", "hd-agent", "bstkdrv",
            "valorant-win64-shipping", "valorant", "vgc", "vgtray", "league of legends", "leagueclientux", "leagueclient",
            "tekkengame-win64-shipping", "tekkengame", "polaris-win64-shipping", "polaris",
            "cs2", "r5apex", "fortniteclient-win64-shipping", "dota2", "robloxplayerbeta",
            "bb-probe", "bloodborne", "play bloodborne", "acu", "ac4bfsp", "ac4bfmp", "magicchessgogo", "moontonmcgglauncher",
            "client-win64-shipping", "wuthering waves", "krlauncher", "sguard64", "sguardsvc64",
            "easyanticheat", "beservice", "battleye", "faceit",
            "dwm", "explorer", "audiodg", "csrss", "lsass", "smss", "wininit", "services", "system", "svchost",
            "memory compression", "registry", "msmpeng", "igfx", "igcctray", "intelcphdcpsvc", "nvdisplay", "nvcontainer", "amdrsserv", "radeonsoftware",
            "elan", "etdctrl", "syntp", "lghub", "razer", "logi", "steelseries", "corsair"
        };

        private static readonly HashSet<string> SafeBackgroundTrimAllowList = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "msedge", "firefox", "brave", "opera", "discord", "spotify", "slack", "teams", "ms-teams",
            "onedrive", "steamwebhelper", "epicwebhelper", "riotclientuxrender"
        };

        internal static string StripExeSuffix(string exeName)
        {
            if (string.IsNullOrEmpty(exeName)) return string.Empty;
            return exeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? exeName.Substring(0, exeName.Length - 4) : exeName;
        }

        internal static bool QueryNtProcessBuffer(ref IntPtr buf, ref int bufSize)
        {
            if (buf == IntPtr.Zero) { bufSize = 262144; buf = Marshal.AllocHGlobal(bufSize); }
            int retLen = 0, status = NtQuerySystemInformation(5, buf, bufSize, out retLen);
            for (int r = 0; r < 4 && status == unchecked((int)0xC0000004); r++)
            {
                int next = Math.Max(bufSize * 2, retLen + 65536);
                Marshal.FreeHGlobal(buf); buf = Marshal.AllocHGlobal(next); bufSize = next;
                status = NtQuerySystemInformation(5, buf, bufSize, out retLen);
            }
            return status == 0;
        }

        internal static void EnumerateProcesses(Func<uint, string, bool> visitor)
        {
            if (visitor == null) return;
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap == IntPtr.Zero || snap == INVALID_HANDLE_VALUE) return;
            try
            {
                var entry = new PROCESSENTRY32W { dwSize = ProcessEntry32Size };
                if (!Process32FirstW(snap, ref entry)) return;
                do { if (entry.th32ProcessID > 4 && !visitor(entry.th32ProcessID, StripExeSuffix(entry.szExeFile))) break; }
                while (Process32NextW(snap, ref entry));
            }
            catch (Exception ex) { Debug.WriteLine("[MemoryPurge] Enum: " + ex.Message); }
            finally { CloseHandle(snap); }
        }

        internal static string QueryProcessNameByPid(uint pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try { return TryGetProcessNameFromHandle(h); } finally { CloseHandle(h); }
        }

        private static string TryGetProcessNameFromHandle(IntPtr hProc)
        {
            try
            {
                StringBuilder sb = _tlsPathBuf ?? (_tlsPathBuf = new StringBuilder(260));
                sb.Clear(); uint size = (uint)sb.Capacity;
                if (QueryFullProcessImageName(hProc, 0, sb, ref size) && size > 0)
                {
                    string full = sb.ToString();
                    int slash = full.LastIndexOf('\\');
                    return StripExeSuffix((slash >= 0 && slash + 1 < full.Length) ? full.Substring(slash + 1) : full);
                }
            }
            catch (Exception ex) { Debug.WriteLine("[MemoryPurge] QueryImage: " + ex.Message); }
            return null;
        }

        private static bool IsProtectedProcessName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            for (int i = 0; i < ProtectedGameAndSystemNames.Length; i++)
                if (name.IndexOf(ProtectedGameAndSystemNames[i], StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        public static int EmptyWorkingSet(IntPtr hwProc)
        {
            if (hwProc == IntPtr.Zero) return 0;
            try
            {
                uint pid = GetProcessId(hwProc);
                if (pid != 0)
                {
                    if (pid == CurrentProcessId) return EmptyWorkingSetRaw(hwProc);
                    string procName = TryGetProcessNameFromHandle(hwProc);
                    if (string.IsNullOrEmpty(procName))
                        try { using (var p = Process.GetProcessById((int)pid)) procName = p.ProcessName; } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    if (!string.IsNullOrEmpty(procName) && IsProtectedProcessName(procName)) return 1;
                }
                return EmptyWorkingSetRaw(hwProc);
            }
            catch (Exception ex) { Debug.WriteLine("[MemoryPurge] EmptyWS: " + ex.Message); return 0; }
        }

        private static void EnsureStandbyPrivilegesOnce()
        {
            if (_privilegesAttempted) return;
            lock (_privLock)
            {
                if (_privilegesAttempted) return;
                EnablePrivilege("SeIncreaseQuotaPrivilege");
                EnablePrivilege("SeProfileSingleProcessPrivilege");
                _privilegesAttempted = true;
            }
        }

        private static bool EnablePrivilege(string name)
        {
            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, ref token)) return false;
                var luid = new LUID();
                if (!LookupPrivilegeValue(null, name, ref luid)) return false;
                var tp = new TOKEN_PRIVILEGES { PrivilegeCount = 1, Privileges = new LUID_AND_ATTRIBUTES { Luid = luid, Attributes = SE_PRIVILEGE_ENABLED } };
                return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero) && Marshal.GetLastWin32Error() == 0;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
            finally { if (token != IntPtr.Zero) CloseHandle(token); }
        }

        public static bool FlushWindowsStandbyList(bool lowPriorityOnly = true)
        {
            try
            {
                EnsureStandbyPrivilegesOnce();
                int cmd = lowPriorityOnly ? MemoryPurgeLowPriorityStandbyList : MemoryPurgeStandbyList;
                GCHandle h = GCHandle.Alloc(cmd, GCHandleType.Pinned);
                try { return NtSetSystemInformation(SystemMemoryListInformation, h.AddrOfPinnedObject(), sizeof(int)) == 0; }
                finally { h.Free(); }
            }
            catch (Exception ex) { Debug.WriteLine("[MemoryPurge] FlushStandby: " + ex.Message); return false; }
        }

        public void GetMemoryMetrics(out double totalGb, out double freeGb, out double usedGb, out double usedPercent)
        {
            totalGb = 16.0; freeGb = 8.0; usedGb = 8.0; usedPercent = 50.0;
            try
            {
                var st = new MEMORYSTATUSEX_NATIVE { dwLength = MemStatusNativeSize };
                if (GlobalMemoryStatusExNative(ref st))
                {
                    const double GB = 1024.0 * 1024.0 * 1024.0;
                    totalGb = Math.Round(st.ullTotalPhys / GB, 1);
                    freeGb = Math.Round(st.ullAvailPhys / GB, 1);
                    usedGb = Math.Round(Math.Max(0.0, totalGb - freeGb), 1);
                    usedPercent = Math.Round((double)st.dwMemoryLoad, 0);
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        internal static long GetCurrentProcessWorkingSetBytes()
        {
            try { PROCESS_MEMORY_COUNTERS c; if (GetProcessMemoryInfo(GetCurrentProcess(), out c, ProcMemCountersSize)) return (long)c.WorkingSetSize.ToUInt64(); }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return 0L;
        }

        private static void TrimIdleBackgroundHelpers(uint excludePid)
        {
            uint fgPid = 0;
            try { IntPtr fg = GetForegroundWindow(); if (fg != IntPtr.Zero) GetWindowThreadProcessId(fg, out fgPid); } catch (Exception ex) { Debug.WriteLine(ex.Message); }

            EnumerateProcesses((pid, procName) =>
            {
                if (pid == CurrentProcessId || pid == fgPid || (excludePid > 0 && pid == excludePid)) return true;
                if (!SafeBackgroundTrimAllowList.Contains(procName) || IsProtectedProcessName(procName)) return true;
                IntPtr h = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (h != IntPtr.Zero) { try { SetProcessWorkingSetSize(h, new IntPtr(-1), new IntPtr(-1)); } finally { CloseHandle(h); } }
                return true;
            });
        }

        public long PurgeSafeBackgroundMemory() { return PurgeSafeBackgroundMemory(0); }

        public long PurgeSafeBackgroundMemory(uint excludePid)
        {
            if (System.Threading.Interlocked.CompareExchange(ref _purgeRunning, 1, 0) != 0) return 0;
            long freed = 0;
            try
            {
                var before = new MEMORYSTATUSEX_NATIVE { dwLength = MemStatusNativeSize };
                GlobalMemoryStatusExNative(ref before);
                TrimIdleBackgroundHelpers(excludePid);
                if (before.dwMemoryLoad >= 75 || before.ullAvailPhys < (3UL * 1024 * 1024 * 1024)) FlushWindowsStandbyList(true);
                TrimCurrentProcessMemory();
                var after = new MEMORYSTATUSEX_NATIVE { dwLength = MemStatusNativeSize };
                if (GlobalMemoryStatusExNative(ref after) && after.ullAvailPhys > before.ullAvailPhys) freed = (long)(after.ullAvailPhys - before.ullAvailPhys);
            }
            catch (Exception ex) { Debug.WriteLine("[MemoryPurge] Purge: " + ex.Message); }
            finally { System.Threading.Interlocked.Exchange(ref _purgeRunning, 0); }
            return freed;
        }

        public void TrimSelfMemory() { TrimCurrentProcessMemory(); }

        public static void TrimCurrentProcessMemory()
        {
            try
            {
                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, true, true);
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        public static long PurgeStandbyList() { return _sharedInstance.PurgeSafeBackgroundMemory(); }
    }
}
