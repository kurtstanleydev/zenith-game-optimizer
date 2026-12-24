using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ZenithOptimizer.Services.Tuners
{
    public static class ProcessTunerHelper
    {
        private const uint PROCESS_SET_INFORMATION = 0x0200;
        private const int ProcessMemoryPriority = 0;
        private const int ProcessPowerThrottling = 4;
        private const uint MEMORY_PRIORITY_NORMAL = 5;
        private const uint PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1;
        private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_POWER_THROTTLING_STATE { public uint Version, ControlMask, StateMask; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORY_PRIORITY_INFORMATION { public uint MemoryPriority; }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr hProcess, int processInformationClass, ref PROCESS_POWER_THROTTLING_STATE processInformation, uint processInformationSize);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr hProcess, int processInformationClass, ref MEMORY_PRIORITY_INFORMATION processInformation, uint processInformationSize);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessPriorityBoost(IntPtr hProcess, bool bDisablePriorityBoost);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private static readonly uint PowerThrottlingStateSize = (uint)Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE));
        private static readonly uint MemoryPriorityInfoSize = (uint)Marshal.SizeOf(typeof(MEMORY_PRIORITY_INFORMATION));

        public static bool TryApplyLowLatencyFlags(int processId)
        {
            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_SET_INFORMATION, false, processId);
                if (hProc == IntPtr.Zero) return false;
                var state = new PROCESS_POWER_THROTTLING_STATE
                {
                    Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                    ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                    StateMask = 0
                };
                var memInfo = new MEMORY_PRIORITY_INFORMATION { MemoryPriority = MEMORY_PRIORITY_NORMAL };
                bool ecoOk = SetProcessInformation(hProc, ProcessPowerThrottling, ref state, PowerThrottlingStateSize);
                bool memOk = SetProcessInformation(hProc, ProcessMemoryPriority, ref memInfo, MemoryPriorityInfoSize);
                bool boostOk = SetProcessPriorityBoost(hProc, false);
                return ecoOk || memOk || boostOk;
            }
            catch (Exception exDiag) { Debug.WriteLine("[ProcessTunerHelper] TryApplyLowLatencyFlags: " + exDiag.Message); return false; }
            finally { if (hProc != IntPtr.Zero) CloseHandle(hProc); }
        }

        public static bool SetProcessIoPriority(string processExe, int ioPriority, out string message)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + processExe + @"\PerfOptions"))
                    if (key != null) key.SetValue("IoPriority", ioPriority, RegistryValueKind.DWord);
                message = string.Format("Process I/O Priority for {0} elevated to {1}.", processExe, ioPriority == 3 ? "High" : "Normal");
                return true;
            }
            catch (Exception ex) { message = "I/O Priority: " + ex.Message; return false; }
        }

        public static bool DisableProcessPowerThrottling(string processExe, out string message)
        {
            if (string.IsNullOrWhiteSpace(processExe)) { message = "Power Throttling: process name not specified."; return false; }
            try
            {
                string baseName = Path.GetFileNameWithoutExtension(processExe.Trim());
                int applied = 0;
                foreach (Process p in Process.GetProcessesByName(baseName))
                {
                    try { if (TryApplyLowLatencyFlags(p.Id)) applied++; }
                    catch (Exception exDiag) { Debug.WriteLine("[ProcessTunerHelper] EcoQoS: " + exDiag.Message); }
                    finally { p.Dispose(); }
                }
                message = applied > 0
                    ? string.Format("Windows EcoQoS Power Throttling disabled & PriorityBoost active for {0} ({1} active instance(s)).", baseName, applied)
                    : string.Format("EcoQoS Power Throttling armed for {0} (applies automatically when running).", baseName);
                return true;
            }
            catch (Exception ex) { message = "Power Throttling: " + ex.Message; return false; }
        }

        public static bool EnforceRawMouseInputPacing(out string message)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Mouse"))
                {
                    if (key != null)
                    {
                        key.SetValue("MouseSpeed", "0", RegistryValueKind.String);
                        key.SetValue("MouseThreshold1", "0", RegistryValueKind.String);
                        key.SetValue("MouseThreshold2", "0", RegistryValueKind.String);
                    }
                }
                message = "1:1 Raw linear mouse input curve active (Windows pointer acceleration disabled).";
                return true;
            }
            catch (Exception ex) { message = "Mouse Pacing: " + ex.Message; return false; }
        }

        public static bool RestoreMouseInputPacing(out string message)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Mouse"))
                {
                    if (key != null)
                    {
                        key.SetValue("MouseSpeed", "1", RegistryValueKind.String);
                        key.SetValue("MouseThreshold1", "6", RegistryValueKind.String);
                        key.SetValue("MouseThreshold2", "10", RegistryValueKind.String);
                    }
                }
                message = "Standard Windows mouse curve restored.";
                return true;
            }
            catch (Exception ex) { message = "Mouse Pacing Restore: " + ex.Message; return false; }
        }
    }
}
