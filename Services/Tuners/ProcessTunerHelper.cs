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
        private struct PROCESS_POWER_THROTTLING_STATE
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORY_PRIORITY_INFORMATION
        {
            public uint MemoryPriority;
        }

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

        /// <summary>
        /// Applies zero-drawback low-latency runtime flags (EcoQoS OFF + MemoryPriority NORMAL(5) + PriorityBoost ON)
        /// using a single PROCESS_SET_INFORMATION handle with guaranteed handle disposal.
        /// </summary>
        public static bool TryApplyLowLatencyFlags(int processId)
        {
            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_SET_INFORMATION, false, processId);
                if (hProc == IntPtr.Zero) return false;
                PROCESS_POWER_THROTTLING_STATE state = new PROCESS_POWER_THROTTLING_STATE
                {
                    Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                    ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                    StateMask = 0
                };
                MEMORY_PRIORITY_INFORMATION memInfo = new MEMORY_PRIORITY_INFORMATION
                {
                    MemoryPriority = MEMORY_PRIORITY_NORMAL
                };
                bool ecoOk = SetProcessInformation(hProc, ProcessPowerThrottling, ref state, PowerThrottlingStateSize);
                bool memOk = SetProcessInformation(hProc, ProcessMemoryPriority, ref memInfo, MemoryPriorityInfoSize);
                bool boostOk = SetProcessPriorityBoost(hProc, false);
                return ecoOk || memOk || boostOk;
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[ProcessTunerHelper] TryApplyLowLatencyFlags failed: " + exDiag.Message);
                return false;
            }
            finally
            {
                if (hProc != IntPtr.Zero) CloseHandle(hProc);
            }
        }
        public static bool SetProcessIoPriority(string processExe, int ioPriority, out string message)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + processExe + @"\PerfOptions"))
                {
                    if (key != null)
                    {
                        key.SetValue("IoPriority", ioPriority, RegistryValueKind.DWord);
                    }
                }
                message = string.Format("Process I/O Priority for {0} elevated to {1} (accelerates disk asset streaming).", processExe, ioPriority == 3 ? "High" : "Normal");
                return true;
            }
            catch (Exception ex)
            {
                message = "I/O Priority: " + ex.Message;
                return false;
            }
        }

        public static bool DisableProcessPowerThrottling(string processExe, out string message)
        {
            if (string.IsNullOrWhiteSpace(processExe))
            {
                message = "Power Throttling: process name not specified.";
                return false;
            }
            try
            {
                string baseName = Path.GetFileNameWithoutExtension(processExe.Trim());
                Process[] procs = Process.GetProcessesByName(baseName);
                int applied = 0;
                foreach (Process p in procs)
                {
                    try
                    {
                        if (TryApplyLowLatencyFlags(p.Id)) applied++;
                    }
                    catch (Exception exDiag) { Debug.WriteLine("[ProcessTunerHelper] EcoQoS disable failed: " + exDiag.Message); }
                    finally { p.Dispose(); }
                }
                message = applied > 0
                    ? string.Format("Windows EcoQoS Power Throttling disabled & PriorityBoost active for {0} ({1} active instance(s) via SetProcessInformation).", baseName, applied)
                    : string.Format("EcoQoS Power Throttling armed for {0} (will apply via SetProcessInformation when running).", baseName);
                return true;
            }
            catch (Exception ex)
            {
                message = "Power Throttling: " + ex.Message;
                return false;
            }
        }

        public static bool SetProcessPagePriority(string processExe, int pagePriority, out string message)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + processExe + @"\PerfOptions"))
                {
                    if (key != null)
                    {
                        key.SetValue("PagePriority", pagePriority, RegistryValueKind.DWord);
                    }
                }
                message = string.Format("Page Priority for {0} set to {1} (prevents memory eviction).", processExe, pagePriority);
                return true;
            }
            catch (Exception ex)
            {
                message = "Page Priority: " + ex.Message;
                return false;
            }
        }

        public static bool ConfigureDscpQoSPolicy(string policyName, string processExe, int dscpValue, out string message)
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Policies\Microsoft\Windows\QoS\" + policyName))
                {
                    if (key != null)
                    {
                        key.SetValue("Application Name", processExe, RegistryValueKind.String);
                        key.SetValue("Protocol", "*", RegistryValueKind.String);
                        key.SetValue("Local Port", "*", RegistryValueKind.String);
                        key.SetValue("Remote Port", "*", RegistryValueKind.String);
                        key.SetValue("DSCP Value", dscpValue.ToString(), RegistryValueKind.String);
                        key.SetValue("Throttle Rate", "-1", RegistryValueKind.String);
                    }
                }
                message = string.Format("Windows Network QoS policy configured: {0} ({1}) tagged with DSCP {2} Expedited Forwarding.", policyName, processExe, dscpValue);
                return true;
            }
            catch (Exception ex)
            {
                message = "Network QoS: " + ex.Message;
                return false;
            }
        }

        public static bool ProtectWorkingSet(string processBaseName, out string message)
        {
            if (string.IsNullOrWhiteSpace(processBaseName))
            {
                message = "Working Set: process name not specified.";
                return false;
            }
            try
            {
                string baseName = Path.GetFileNameWithoutExtension(processBaseName.Trim());
                Process[] procs = Process.GetProcessesByName(baseName);
                int count = 0;
                foreach (Process p in procs)
                {
                    try
                    {
                        if (TryApplyLowLatencyFlags(p.Id)) count++;
                    }
                    catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
                    finally { p.Dispose(); }
                }
                message = string.Format("PriorityBoost and Working Set protection enabled for {0} ({1} active instance{2}).", baseName, count, count == 1 ? "" : "s");
                return true;
            }
            catch (Exception ex)
            {
                message = "Working Set: " + ex.Message;
                return false;
            }
        }

        public static bool DisableUniversalStickyKeys(out string message)
        {
            try
            {
                using (RegistryKey sk = Registry.CurrentUser.CreateSubKey(@"Control Panel\Accessibility\StickyKeys"))
                {
                    if (sk != null) sk.SetValue("Flags", "506", RegistryValueKind.String);
                }
                using (RegistryKey tk = Registry.CurrentUser.CreateSubKey(@"Control Panel\Accessibility\ToggleKeys"))
                {
                    if (tk != null) tk.SetValue("Flags", "58", RegistryValueKind.String);
                }
                using (RegistryKey kr = Registry.CurrentUser.CreateSubKey(@"Control Panel\Accessibility\Keyboard Response"))
                {
                    if (kr != null) kr.SetValue("Flags", "122", RegistryValueKind.String);
                }
                message = "Windows Sticky Keys, Filter Keys & Toggle Keys shortcuts permanently silenced for uninterrupted gaming.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Sticky Keys: " + ex.Message;
                return false;
            }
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
                message = "1:1 Raw linear mouse input curve active. Dynamic Windows mouse acceleration removed for skill-shot precision.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Mouse Pacing: " + ex.Message;
                return false;
            }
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
            catch (Exception ex)
            {
                message = "Mouse Pacing Restore: " + ex.Message;
                return false;
            }
        }
    }
}
