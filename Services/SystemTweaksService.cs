using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Security.Principal;
using Microsoft.Win32;

namespace ZenithOptimizer.Services
{
    public class SystemTweaksService
    {
        private const string GameConfigStoreKey = @"System\GameConfigStore";
        private const string GameDvrKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\GameDVR";
        private const string MmcssProfileKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        private const string MmcssGamesKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games";
        private const string GameBarKey = @"Software\Microsoft\GameBar";
        private const string CpuRegistryKey = @"HARDWARE\DESCRIPTION\System\CentralProcessor\0";

        private static readonly bool _isAdmin = ComputeIsAdministrator();
        private readonly object _mmcssLock = new object();
        private bool _hasMmcssSnapshot = false;
        private bool _hasProfileSnapshot = false;
        private bool _mmcssApplied = false;
        private object _origGpuPriority, _origPriority, _origSchedulingCategory, _origSfioPriority;
        private RegistryValueKind _origGpuPriorityKind, _origPriorityKind, _origSchedulingCategoryKind, _origSfioPriorityKind;
        private object _origSystemResponsiveness, _origNetworkThrottlingIndex;
        private RegistryValueKind _origSystemResponsivenessKind, _origNetworkThrottlingIndexKind;

        private string _cachedCpuName = null;
        private string _cachedGpuName = null;
        private bool? _cachedGameDvrDisabled = null;
        private bool? _cachedGameModeEnabled = null;
        private string _cachedHagsStatus = null;

        public void InvalidateCache()
        {
            _cachedGameDvrDisabled = null;
            _cachedGameModeEnabled = null;
            _cachedHagsStatus = null;
        }

        public string GetCpuName()
        {
            if (_cachedCpuName != null) return _cachedCpuName;

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(CpuRegistryKey))
                {
                    if (key != null)
                    {
                        object name = key.GetValue("ProcessorNameString");
                        if (name != null && !string.IsNullOrEmpty(name.ToString()))
                        {
                            _cachedCpuName = name.ToString().Trim();
                            return _cachedCpuName;
                        }
                    }
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }

            _cachedCpuName = "Intel(R) Core(TM) Processor";
            return _cachedCpuName;
        }

        private static bool IsAdministrator()
        {
            return _isAdmin;
        }

        private static bool ComputeIsAdministrator()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); return false; }
        }

        public string GetGpuName()
        {
            if (_cachedGpuName != null) return _cachedGpuName;

            string firstGpu = null;
            string dedicatedGpu = null;
            try
            {
                string[] slots = new[] { "0000", "0001", "0002", "0003" };
                foreach (string slot in slots)
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\" + slot))
                    {
                        if (key == null) continue;
                        object desc = key.GetValue("DriverDesc");
                        if (desc == null) continue;
                        string name = desc.ToString().Trim();
                        if (string.IsNullOrEmpty(name)) continue;

                        if (firstGpu == null) firstGpu = name;
                        if (name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("GeForce", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            dedicatedGpu = name;
                            break;
                        }
                    }
                }
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }

            _cachedGpuName = dedicatedGpu ?? firstGpu ?? "Graphics Adapter";
            return _cachedGpuName;
        }

        public bool IsGameDvrDisabled()
        {
            if (_cachedGameDvrDisabled.HasValue) return _cachedGameDvrDisabled.Value;

            try
            {
                bool storeDisabled = false;
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(GameConfigStoreKey))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("GameDVR_Enabled");
                        storeDisabled = (val is int && (int)val == 0);
                    }
                }

                bool appCaptureDisabled = true;
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(GameDvrKey))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppCaptureEnabled");
                        if (val is int) appCaptureDisabled = ((int)val == 0);
                    }
                }

                _cachedGameDvrDisabled = (storeDisabled && appCaptureDisabled);
                return _cachedGameDvrDisabled.Value;
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
            _cachedGameDvrDisabled = false;
            return false;
        }

        public bool SetGameDvrDisabled(bool disable, out string message)
        {
            try
            {
                int targetVal = disable ? 0 : 1;
                bool wroteStore = false;
                bool wroteDvr = false;

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(GameConfigStoreKey))
                {
                    if (key != null)
                    {
                        key.SetValue("GameDVR_Enabled", targetVal, RegistryValueKind.DWord);
                        wroteStore = true;
                    }
                }

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(GameDvrKey))
                {
                    if (key != null)
                    {
                        key.SetValue("AppCaptureEnabled", targetVal, RegistryValueKind.DWord);
                        wroteDvr = true;
                    }
                }

                if (!wroteStore || !wroteDvr)
                {
                    _cachedGameDvrDisabled = null;
                    message = "Failed to write Windows GameDVR registry keys.";
                    return false;
                }

                _cachedGameDvrDisabled = disable;
                message = disable
                    ? "Windows GameDVR background recording disabled (saves GPU encoder cycles)."
                    : "Windows GameDVR restored to standard defaults.";
                return true;
            }
            catch (Exception ex)
            {
                _cachedGameDvrDisabled = null;
                message = "Failed to update GameDVR settings: " + ex.Message;
                return false;
            }
        }

        public bool IsWindowsGameModeEnabled()
        {
            if (_cachedGameModeEnabled.HasValue) return _cachedGameModeEnabled.Value;

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(GameBarKey))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AutoGameModeEnabled");
                        if (val is int)
                        {
                            _cachedGameModeEnabled = ((int)val == 1);
                            return _cachedGameModeEnabled.Value;
                        }
                    }
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
            _cachedGameModeEnabled = true;
            return true; // Windows default when key is absent is enabled
        }

        public bool SetWindowsGameMode(bool enable, out string message)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(GameBarKey))
                {
                    if (key != null)
                    {
                        key.SetValue("AutoGameModeEnabled", enable ? 1 : 0, RegistryValueKind.DWord);
                        _cachedGameModeEnabled = enable;
                        message = enable ? "Windows Game Mode priority enabled." : "Windows Game Mode disabled.";
                        return true;
                    }
                }
                message = "Unable to access GameBar registry key.";
                return false;
            }
            catch (Exception ex)
            {
                message = "Failed to update Game Mode: " + ex.Message;
                return false;
            }
        }

        public bool IsMmcssOptimized()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(MmcssGamesKey))
                {
                    object sched = (key != null) ? key.GetValue("Scheduling Category") : null;
                    if (sched != null && sched.ToString().Equals("High", StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
            return false;
        }

        private static void SnapshotMmcssValue(RegistryKey key, string name, out object value, out RegistryValueKind kind)
        {
            value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            kind = (value != null) ? key.GetValueKind(name) : RegistryValueKind.Unknown;
        }

        private static void RestoreMmcssValue(RegistryKey key, string name, object value, RegistryValueKind kind)
        {
            if (value != null) key.SetValue(name, value, kind);
            else key.DeleteValue(name, false);
        }

        private void ApplyMmcssSystemProfile(bool enable)
        {
            try
            {
                using (RegistryKey profileKey = Registry.LocalMachine.OpenSubKey(MmcssProfileKey, true))
                {
                    if (profileKey == null) return;
                    if (enable)
                    {
                        if (!_hasProfileSnapshot)
                        {
                            SnapshotMmcssValue(profileKey, "SystemResponsiveness", out _origSystemResponsiveness, out _origSystemResponsivenessKind);
                            SnapshotMmcssValue(profileKey, "NetworkThrottlingIndex", out _origNetworkThrottlingIndex, out _origNetworkThrottlingIndexKind);
                            _hasProfileSnapshot = true;
                        }
                        profileKey.SetValue("SystemResponsiveness", 10, RegistryValueKind.DWord);
                        profileKey.SetValue("NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord);
                    }
                    else if (_hasProfileSnapshot)
                    {
                        RestoreMmcssValue(profileKey, "SystemResponsiveness", _origSystemResponsiveness, _origSystemResponsivenessKind);
                        RestoreMmcssValue(profileKey, "NetworkThrottlingIndex", _origNetworkThrottlingIndex, _origNetworkThrottlingIndexKind);
                        _hasProfileSnapshot = false;
                    }
                    else
                    {
                        profileKey.SetValue("SystemResponsiveness", 20, RegistryValueKind.DWord);
                        profileKey.SetValue("NetworkThrottlingIndex", 10, RegistryValueKind.DWord);
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine("[SystemTweaks] ApplyMmcssSystemProfile error: " + ex.Message); }
        }

        public bool SetMmcssGamingPriority(bool enable, out string message)
        {
            if (!IsAdministrator())
            {
                Debug.WriteLine("[SystemTweaks] SetMmcssGamingPriority(" + enable + ") skipped: process is not elevated.");
                message = "Administrator privileges required to update system multimedia profile.";
                return false;
            }

            lock (_mmcssLock)
            {
                if (enable && _mmcssApplied)
                {
                    message = "DirectX & GPU queue priority elevated to High (MMCSS Gaming).";
                    return true;
                }

                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(MmcssGamesKey, true))
                    {
                        if (key != null)
                        {
                            if (enable)
                            {
                                if (!_hasMmcssSnapshot)
                                {
                                    SnapshotMmcssValue(key, "GPU Priority", out _origGpuPriority, out _origGpuPriorityKind);
                                    SnapshotMmcssValue(key, "Priority", out _origPriority, out _origPriorityKind);
                                    SnapshotMmcssValue(key, "Scheduling Category", out _origSchedulingCategory, out _origSchedulingCategoryKind);
                                    SnapshotMmcssValue(key, "SFIO Priority", out _origSfioPriority, out _origSfioPriorityKind);
                                    _hasMmcssSnapshot = true;
                                }
                                key.SetValue("GPU Priority", 8, RegistryValueKind.DWord);
                                key.SetValue("Priority", 6, RegistryValueKind.DWord);
                                key.SetValue("Scheduling Category", "High", RegistryValueKind.String);
                                key.SetValue("SFIO Priority", "High", RegistryValueKind.String);
                                ApplyMmcssSystemProfile(true);
                                _mmcssApplied = true;
                                message = "DirectX & GPU queue priority elevated to High (MMCSS Gaming).";
                            }
                            else
                            {
                                if (_hasMmcssSnapshot)
                                {
                                    RestoreMmcssValue(key, "GPU Priority", _origGpuPriority, _origGpuPriorityKind);
                                    RestoreMmcssValue(key, "Priority", _origPriority, _origPriorityKind);
                                    RestoreMmcssValue(key, "Scheduling Category", _origSchedulingCategory, _origSchedulingCategoryKind);
                                    RestoreMmcssValue(key, "SFIO Priority", _origSfioPriority, _origSfioPriorityKind);
                                    _hasMmcssSnapshot = false;
                                }
                                else
                                {
                                    key.SetValue("GPU Priority", 8, RegistryValueKind.DWord);
                                    key.SetValue("Priority", 2, RegistryValueKind.DWord);
                                    key.SetValue("Scheduling Category", "Medium", RegistryValueKind.String);
                                    key.SetValue("SFIO Priority", "Normal", RegistryValueKind.String);
                                }
                                ApplyMmcssSystemProfile(false);
                                _mmcssApplied = false;
                                message = "MMCSS Gaming priority restored to standard defaults.";
                            }
                            return true;
                        }
                    }
                    message = "Administrator privileges required to update system multimedia profile.";
                    return false;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("[SystemTweaks] SetMmcssGamingPriority error: " + ex.Message);
                    message = "Failed to update GPU scheduling priority: " + ex.Message;
                    return false;
                }
            }
        }

        public void StabilizeAudioEngine()
        {
            try
            {
                // audiodg.exe is the Windows Audio Device Graph.
                // In teamfights with multiple sound effects, audio buffer underruns cause frame stutters.
                MemoryPurgeService.EnumerateProcesses((pid, procName) =>
                {
                    if (!string.Equals(procName, "audiodg", StringComparison.OrdinalIgnoreCase)) return true;
                    try
                    {
                        using (Process p = Process.GetProcessById((int)pid))
                        {
                            if (!p.HasExited)
                            {
                                p.PriorityBoostEnabled = true;
                                if (p.PriorityClass == ProcessPriorityClass.Normal)
                                    p.PriorityClass = ProcessPriorityClass.AboveNormal;
                            }
                        }
                    }
                    catch (Exception exDiag) { Debug.WriteLine("[SystemTweaks] StabilizeAudioEngine PID error: " + exDiag.Message); }
                    return true;
                });
            }
            catch (Exception exDiag) { Debug.WriteLine("[SystemTweaks] StabilizeAudioEngine error: " + exDiag.Message); }
        }

        public string GetHagsStatus()
        {
            if (_cachedHagsStatus != null) return _cachedHagsStatus;

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers"))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("HwSchMode");
                        if (val is int && (int)val == 2)
                        {
                            _cachedHagsStatus = "Active (Hardware-Accelerated GPU Scheduling)";
                            return _cachedHagsStatus;
                        }
                    }
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
            _cachedHagsStatus = "Standard / Balanced";
            return _cachedHagsStatus;
        }

        public string GetPerformanceConflictSummary(bool isEmulator)
        {
            var warnings = new List<string>();
            try
            {
                uint boostMode;
                if (PowerPlanService.TryReadActiveAcSetting(PowerPlanService.PerfBoostModeGuid, out boostMode) && boostMode == 0)
                    warnings.Add("CPU Turbo Boost disabled (PERFBOOSTMODE=0)");
            }
            catch (Exception exDiag) { Debug.WriteLine("[SystemTweaks] Boost check: " + exDiag.Message); }

            try
            {
                bool memReductRunning = false;
                MemoryPurgeService.EnumerateProcesses((pid, procName) =>
                {
                    if (string.Equals(procName, "memreduct", StringComparison.OrdinalIgnoreCase))
                    {
                        memReductRunning = true;
                        return false;
                    }
                    return true;
                });
                if (memReductRunning)
                    warnings.Add("memreduct.exe active (trims game Working Set / causes page-fault stutters)");
            }
            catch (Exception exDiag) { Debug.WriteLine("[SystemTweaks] Process conflict check: " + exDiag.Message); }

            if (isEmulator && IsVbsOrHvciEnabled())
                warnings.Add("VBS/HVCI active (forces Hyper-V NEM overhead on BlueStacks)");

            return warnings.Count > 0 ? ("Host bottleneck detected: " + string.Join("; ", warnings) + ".") : null;
        }

        private static bool IsVbsOrHvciEnabled()
        {
            try
            {
                using (RegistryKey dg = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard"))
                {
                    object vbs = (dg != null) ? dg.GetValue("EnableVirtualizationBasedSecurity") : null;
                    if (vbs is int && (int)vbs == 1) return true;
                }
                using (RegistryKey hvci = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity"))
                {
                    object en = (hvci != null) ? hvci.GetValue("Enabled") : null;
                    if (en is int && (int)en == 1) return true;
                }
            }
            catch (Exception exDiag) { Debug.WriteLine("[SystemTweaks] VBS/HVCI check: " + exDiag.Message); }
            return false;
        }
    }
}
