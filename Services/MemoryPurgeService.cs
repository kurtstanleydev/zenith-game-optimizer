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
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;

            public MEMORYSTATUSEX()
            {
                this.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX_NATIVE
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile;
            public ulong ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_MEMORY_COUNTERS
        {
            public uint cb, PageFaultCount;
            public UIntPtr PeakWorkingSetSize, WorkingSetSize;
            public UIntPtr QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage;
            public UIntPtr QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage;
            public UIntPtr PagefileUsage, PeakPagefileUsage;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PROCESSENTRY32W
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID { public uint LowPart; public int HighPart; }

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID_AND_ATTRIBUTES { public LUID Luid; public uint Attributes; }

        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_PRIVILEGES { public uint PrivilegeCount; public LUID_AND_ATTRIBUTES Privileges; }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", EntryPoint = "GlobalMemoryStatusEx", SetLastError = true)]
        private static extern bool GlobalMemoryStatusExNative(ref MEMORYSTATUSEX_NATIVE lpBuffer);

        [DllImport("psapi.dll", EntryPoint = "EmptyWorkingSet")]
        private static extern int EmptyWorkingSetRaw(IntPtr hwProc);

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool GetProcessMemoryInfo(IntPtr hProcess, out PROCESS_MEMORY_COUNTERS counters, uint size);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint GetProcessId(IntPtr Process);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32W lppe);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("ntdll.dll")]
        private static extern int NtSetSystemInformation(int SystemInformationClass, IntPtr SystemInformation, int SystemInformationLength);

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(int SystemInformationClass, IntPtr SystemInformation, int SystemInformationLength, out int ReturnLength);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, ref IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        private static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, ref LUID lpLuid);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges, ref TOKEN_PRIVILEGES NewState, uint BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private const int SystemMemoryListInformation = 80;
        private const int MemoryPurgeStandbyList = 4;
        private const int MemoryPurgeLowPriorityStandbyList = 5;
        private const int SE_PRIVILEGE_ENABLED = 0x00000002;
        private const string SE_INCREASE_QUOTA_NAME = "SeIncreaseQuotaPrivilege";
        private const string SE_PROFILE_SINGLE_PROCESS_NAME = "SeProfileSingleProcessPrivilege";
        private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        private const uint TOKEN_QUERY = 0x0008;
        private const uint PROCESS_SET_QUOTA = 0x0100;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint TH32CS_SNAPPROCESS = 0x00000002;
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        internal static readonly uint CurrentProcessId = GetCurrentProcessId();
        private static readonly uint ProcessEntry32Size = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32W));
        private static readonly uint MemStatusNativeSize = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX_NATIVE));
        private static readonly uint ProcMemCountersSize = (uint)Marshal.SizeOf(typeof(PROCESS_MEMORY_COUNTERS));
        private static readonly MemoryPurgeService _sharedInstance = new MemoryPurgeService();
        private static readonly object _privLock = new object();
        private static bool _privilegesAttempted = false;
        private static int _purgeRunning = 0;
        [ThreadStatic]
        private static StringBuilder _tlsPathBuf;

        // Processes that must NEVER have their working set evicted (active games, anti-cheat, DWM, Intel UMA/GPU, OS core)
        private static readonly string[] ProtectedGameAndSystemNames = new string[]
        {
            "hd-player", "bluestacks", "bstksvc", "hd-adb", "hd-agent", "bstkdrv",
            "valorant-win64-shipping", "valorant", "vgc", "vgtray",
            "league of legends", "leagueclientux", "leagueclient",
            "tekkengame-win64-shipping", "tekkengame", "polaris-win64-shipping", "polaris",
            "cs2", "r5apex", "fortniteclient-win64-shipping", "dota2", "robloxplayerbeta",
            "bb-probe", "bloodborne", "play bloodborne", "acu", "ac4bfsp", "ac4bfmp", "magicchessgogo", "moontonmcgglauncher",
            "client-win64-shipping", "wuthering waves", "krlauncher", "sguard64", "sguardsvc64",
            "easyanticheat", "beservice", "battleye", "faceit",
            "dwm", "explorer", "audiodg", "csrss", "lsass", "smss", "wininit", "services", "system", "svchost",
            "memory compression", "registry", "msmpeng", "igfx", "igcctray", "intelcphdcpsvc", "nvdisplay", "nvcontainer", "amdrsserv", "radeonsoftware",
            "elan", "etdctrl", "syntp", "lghub", "razer", "logi", "steelseries", "corsair"
        };

        // Explicit allowlist of heavy non-game background desktop helpers safe to trim when NOT in the foreground
        private static readonly HashSet<string> SafeBackgroundTrimAllowList = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "msedge", "firefox", "brave", "opera",
            "discord", "spotify", "slack", "teams", "ms-teams",
            "onedrive", "steamwebhelper", "epicwebhelper", "riotclientuxrender"
        };

        internal static string StripExeSuffix(string exeName)
        {
            if (string.IsNullOrEmpty(exeName)) return string.Empty;
            return exeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? exeName.Substring(0, exeName.Length - 4)
                : exeName;
        }

        internal static bool QueryNtProcessBuffer(ref IntPtr buf, ref int bufSize)
        {
            if (buf == IntPtr.Zero) { bufSize = 262144; buf = Marshal.AllocHGlobal(bufSize); }
            int retLen = 0;
            int status = NtQuerySystemInformation(5, buf, bufSize, out retLen);
            for (int retry = 0; retry < 4 && status == unchecked((int)0xC0000004); retry++)
            {
                int newSize = Math.Max(bufSize * 2, retLen + 65536);
                Marshal.FreeHGlobal(buf);
                buf = Marshal.AllocHGlobal(newSize);
                bufSize = newSize;
                status = NtQuerySystemInformation(5, buf, bufSize, out retLen);
            }
            return status == 0;
        }

        internal static void EnumerateProcesses(Func<uint, string, bool> visitor)
        {
            if (visitor == null) return;
            IntPtr snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snapshot == IntPtr.Zero || snapshot == INVALID_HANDLE_VALUE) return;

            try
            {
                PROCESSENTRY32W entry = new PROCESSENTRY32W();
                entry.dwSize = ProcessEntry32Size;
                if (!Process32FirstW(snapshot, ref entry)) return;

                do
                {
                    if (entry.th32ProcessID <= 4) continue;
                    if (!visitor(entry.th32ProcessID, StripExeSuffix(entry.szExeFile)))
                        break;
                }
                while (Process32NextW(snapshot, ref entry));
            }
            catch (Exception exDiag) { Debug.WriteLine("[MemoryPurge] EnumerateProcesses error: " + exDiag.Message); }
            finally { CloseHandle(snapshot); }
        }

        internal static string QueryProcessNameByPid(uint pid)
        {
            IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero) return null;
            try { return TryGetProcessNameFromHandle(hProc); }
            finally { CloseHandle(hProc); }
        }

        private static string TryGetProcessNameFromHandle(IntPtr hProc)
        {
            try
            {
                StringBuilder sb = _tlsPathBuf;
                if (sb == null) { sb = new StringBuilder(260); _tlsPathBuf = sb; }
                sb.Clear();
                uint size = (uint)sb.Capacity;
                if (QueryFullProcessImageName(hProc, 0, sb, ref size) && size > 0)
                {
                    string fullPath = sb.ToString();
                    int slash = fullPath.LastIndexOf('\\');
                    string fileName = (slash >= 0 && slash + 1 < fullPath.Length) ? fullPath.Substring(slash + 1) : fullPath;
                    return StripExeSuffix(fileName);
                }
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[MemoryPurge] QueryFullProcessImageName error: " + exDiag.Message);
            }
            return null;
        }

        private static bool IsProtectedProcessName(string name)
        {
            if (string.IsNullOrEmpty(name)) return true;
            for (int i = 0; i < ProtectedGameAndSystemNames.Length; i++)
            {
                if (name.IndexOf(ProtectedGameAndSystemNames[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Safely trims working set for background helper utilities while blocking eviction on
        /// active game engines, anti-cheat services, DWM compositor, Intel UMA / GPU helpers, and OS core processes.
        /// </summary>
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
                    {
                        try
                        {
                            using (var proc = Process.GetProcessById((int)pid))
                            {
                                procName = proc.ProcessName;
                            }
                        }
                        catch (Exception exDiag) { Debug.WriteLine("[MemoryPurge] Process lookup error: " + exDiag.Message); }
                    }

                    if (!string.IsNullOrEmpty(procName) && IsProtectedProcessName(procName)) return 1;
                }
                return EmptyWorkingSetRaw(hwProc);
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[MemoryPurge] EmptyWorkingSet error: " + exDiag.Message);
                return 0;
            }
        }

        private static void EnsureStandbyPrivilegesOnce()
        {
            if (_privilegesAttempted) return;
            lock (_privLock)
            {
                if (_privilegesAttempted) return;
                EnablePrivilege(SE_INCREASE_QUOTA_NAME);
                EnablePrivilege(SE_PROFILE_SINGLE_PROCESS_NAME);
                _privilegesAttempted = true;
            }
        }

        private static bool EnablePrivilege(string privilegeName)
        {
            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, ref token))
                    return false;

                LUID luid = new LUID();
                if (!LookupPrivilegeValue(null, privilegeName, ref luid))
                    return false;

                TOKEN_PRIVILEGES tp = new TOKEN_PRIVILEGES();
                tp.PrivilegeCount = 1;
                tp.Privileges.Luid = luid;
                tp.Privileges.Attributes = SE_PRIVILEGE_ENABLED;

                if (!AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero))
                    return false;

                return Marshal.GetLastWin32Error() == 0;
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[MemoryPurge] EnablePrivilege error: " + exDiag.Message);
                return false;
            }
            finally
            {
                if (token != IntPtr.Zero) CloseHandle(token);
            }
        }

        public static bool FlushWindowsStandbyList(bool lowPriorityOnly = true)
        {
            try
            {
                EnsureStandbyPrivilegesOnce();

                // Default to MemoryPurgeLowPriorityStandbyList (5) to protect DWM compositor, Intel UMA surfaces, and DirectFlip backbuffers
                int command = lowPriorityOnly ? MemoryPurgeLowPriorityStandbyList : MemoryPurgeStandbyList;
                GCHandle handle = GCHandle.Alloc(command, GCHandleType.Pinned);
                try
                {
                    int status = NtSetSystemInformation(SystemMemoryListInformation, handle.AddrOfPinnedObject(), Marshal.SizeOf(typeof(int)));
                    return status == 0;
                }
                finally { handle.Free(); }
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[MemoryPurge] FlushWindowsStandbyList error: " + exDiag.Message);
                return false;
            }
        }

        public void GetMemoryMetrics(out double totalGb, out double freeGb, out double usedGb, out double usedPercent)
        {
            totalGb = 16.0;
            freeGb = 8.0;
            usedGb = 8.0;
            usedPercent = 50.0;

            try
            {
                MEMORYSTATUSEX_NATIVE memStatus = new MEMORYSTATUSEX_NATIVE();
                memStatus.dwLength = MemStatusNativeSize;
                if (GlobalMemoryStatusExNative(ref memStatus))
                {
                    const double BytesPerGb = 1024.0 * 1024.0 * 1024.0;
                    totalGb = Math.Round(memStatus.ullTotalPhys / BytesPerGb, 1);
                    freeGb = Math.Round(memStatus.ullAvailPhys / BytesPerGb, 1);
                    usedGb = Math.Round(Math.Max(0.0, totalGb - freeGb), 1);
                    usedPercent = Math.Round((double)memStatus.dwMemoryLoad, 0);
                }
            }
            catch (Exception exDiag) { Debug.WriteLine("[MemoryPurge] GetMemoryMetrics error: " + exDiag.Message); }
        }

        internal static long GetCurrentProcessWorkingSetBytes()
        {
            try
            {
                PROCESS_MEMORY_COUNTERS counters;
                if (GetProcessMemoryInfo(GetCurrentProcess(), out counters, ProcMemCountersSize))
                {
                    return (long)counters.WorkingSetSize.ToUInt64();
                }
            }
            catch (Exception exDiag) { Debug.WriteLine("[MemoryPurge] GetProcessMemoryInfo error: " + exDiag.Message); }
            return 0L;
        }

        private static void TrimIdleBackgroundHelpers(uint excludePid)
        {
            uint foregroundPid = 0;
            try
            {
                IntPtr fgHwnd = GetForegroundWindow();
                if (fgHwnd != IntPtr.Zero) GetWindowThreadProcessId(fgHwnd, out foregroundPid);
            }
            catch (Exception exDiag) { Debug.WriteLine("[MemoryPurge] Foreground PID error: " + exDiag.Message); }

            EnumerateProcesses((pid, procName) =>
            {
                if (pid == CurrentProcessId || pid == foregroundPid || (excludePid > 0 && pid == excludePid)) return true;
                if (!SafeBackgroundTrimAllowList.Contains(procName) || IsProtectedProcessName(procName)) return true;

                // Least-privilege quota handle only (anti-cheat compliant, no VM read/write rights)
                IntPtr hProc = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (hProc != IntPtr.Zero)
                {
                    try { SetProcessWorkingSetSize(hProc, new IntPtr(-1), new IntPtr(-1)); }
                    finally { CloseHandle(hProc); }
                }
                return true;
            });
        }

        public long PurgeSafeBackgroundMemory() { return PurgeSafeBackgroundMemory(0); }

        public long PurgeSafeBackgroundMemory(uint excludePid)
        {
            if (System.Threading.Interlocked.CompareExchange(ref _purgeRunning, 1, 0) != 0) return 0;
            long freedBytes = 0;
            try
            {
                MEMORYSTATUSEX_NATIVE before = new MEMORYSTATUSEX_NATIVE();
                before.dwLength = MemStatusNativeSize;
                GlobalMemoryStatusExNative(ref before);

                TrimIdleBackgroundHelpers(excludePid);

                bool isUnderMemoryPressure = before.dwMemoryLoad >= 75 || before.ullAvailPhys < (3UL * 1024 * 1024 * 1024);
                if (isUnderMemoryPressure) FlushWindowsStandbyList(lowPriorityOnly: true);

                TrimCurrentProcessMemory();

                MEMORYSTATUSEX_NATIVE after = new MEMORYSTATUSEX_NATIVE();
                after.dwLength = MemStatusNativeSize;
                if (GlobalMemoryStatusExNative(ref after) && after.ullAvailPhys > before.ullAvailPhys)
                    freedBytes = (long)(after.ullAvailPhys - before.ullAvailPhys);
            }
            catch (Exception exDiag) { Debug.WriteLine("[MemoryPurge] PurgeSafeBackgroundMemory error: " + exDiag.Message); }
            finally { System.Threading.Interlocked.Exchange(ref _purgeRunning, 0); }

            return freedBytes;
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
            catch (Exception exDiag) { Debug.WriteLine("[MemoryPurge] TrimCurrentProcessMemory error: " + exDiag.Message); }
        }

        public static long PurgeStandbyList()
        {
            return _sharedInstance.PurgeSafeBackgroundMemory();
        }
    }
}
