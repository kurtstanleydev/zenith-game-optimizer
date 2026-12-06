using System;
using System.Runtime.InteropServices;

namespace ZenithOptimizer.Models
{
    public class SystemTelemetry
    {
        private const int RelationProcessorCore = 0;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetLogicalProcessorInformationEx(int relationshipType, IntPtr buffer, ref uint returnedLength);

        private static int _cachedPhysicalCores = 0;
        private static int _cachedLogicalCores = 0;
        private static readonly object _coreLock = new object();

        public double CpuUsagePercent { get; set; }
        public int PhysicalCoreCount { get; set; }
        public int LogicalCoreCount { get; set; }
        public string CpuName { get; set; }
        public string GpuName { get; set; }
        public double TotalRamGb { get; set; }
        public double UsedRamGb { get; set; }
        public double FreeRamGb { get; set; }
        public double RamUsagePercent { get; set; }
        public double CurrentTimerResolutionMs { get; set; }
        public string ActivePowerPlanName { get; set; }
        public string ActiveGameName { get; set; }
        public bool IsGameRunning { get; set; }
        public bool IsHagsActive { get; set; }
        public bool IsGameModeActive { get; set; }
        public bool IsGameDvrDisabled { get; set; }

        public static void GetProcessorTopology(out int physicalCores, out int logicalCores)
        {
            if (_cachedPhysicalCores > 0 && _cachedLogicalCores > 0)
            {
                physicalCores = _cachedPhysicalCores;
                logicalCores = _cachedLogicalCores;
                return;
            }

            lock (_coreLock)
            {
                if (_cachedPhysicalCores > 0 && _cachedLogicalCores > 0)
                {
                    physicalCores = _cachedPhysicalCores;
                    logicalCores = _cachedLogicalCores;
                    return;
                }

                int phys = 0;
                int logi = Environment.ProcessorCount;

                try
                {
                    uint len = 0;
                    GetLogicalProcessorInformationEx(RelationProcessorCore, IntPtr.Zero, ref len);
                    if (len > 0 && len < 1048576)
                    {
                        IntPtr buf = Marshal.AllocHGlobal((int)len);
                        try
                        {
                            if (GetLogicalProcessorInformationEx(RelationProcessorCore, buf, ref len))
                            {
                                int offset = 0;
                                while (offset + 8 <= (int)len)
                                {
                                    int rel = Marshal.ReadInt32(buf, offset);
                                    int size = Marshal.ReadInt32(buf, offset + 4);
                                    if (size <= 0) break;
                                    if (rel == RelationProcessorCore) phys++;
                                    offset += size;
                                }
                            }
                        }
                        finally { Marshal.FreeHGlobal(buf); }
                    }
                }
                catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }

                if (phys <= 0) phys = logi > 1 ? logi / 2 : 1;

                _cachedPhysicalCores = phys;
                _cachedLogicalCores = logi;

                physicalCores = phys;
                logicalCores = logi;
            }
        }

        public SystemTelemetry()
        {
            int phys, logi;
            GetProcessorTopology(out phys, out logi);
            PhysicalCoreCount = phys;
            LogicalCoreCount = logi;
            CpuName = "Intel Processor";
            GpuName = "Graphics Adapter";
            CurrentTimerResolutionMs = 15.625;
            ActivePowerPlanName = "Balanced";
            ActiveGameName = "None (Monitoring Active)";
            IsGameRunning = false;
            IsHagsActive = false;
            IsGameModeActive = true;
            IsGameDvrDisabled = true;
        }
    }
}
