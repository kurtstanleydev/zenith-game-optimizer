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
        private bool _hasMmcssSnapshot, _hasProfileSnapshot, _mmcssApplied;
        private object _origGpuPriority, _origPriority, _origSchedulingCategory, _origSfioPriority, _origSystemResponsiveness, _origNetworkThrottlingIndex;
        private RegistryValueKind _origGpuPriorityKind, _origPriorityKind, _origSchedulingCategoryKind, _origSfioPriorityKind, _origSystemResponsivenessKind, _origNetworkThrottlingIndexKind;

        private string _cachedCpuName, _cachedGpuName, _cachedHagsStatus;
        private bool? _cachedGameDvrDisabled, _cachedGameModeEnabled;

        public void InvalidateCache() { _cachedGameDvrDisabled = null; _cachedGameModeEnabled = null; _cachedHagsStatus = null; }

        private static bool ComputeIsAdministrator()
        {
            try { using (var id = WindowsIdentity.GetCurrent()) return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator); }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
        }

        public string GetCpuName()
        {
            if (_cachedCpuName != null) return _cachedCpuName;
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(CpuRegistryKey))
                {
                    object name = key != null ? key.GetValue("ProcessorNameString") : null;
                    if (name != null && !string.IsNullOrEmpty(name.ToString())) return (_cachedCpuName = name.ToString().Trim());
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return (_cachedCpuName = "Intel(R) Core(TM) Processor");
        }

        public string GetGpuName()
        {
            if (_cachedGpuName != null) return _cachedGpuName;
            string firstGpu = null, dedicatedGpu = null;
            try
            {
                foreach (string slot in new[] { "0000", "0001", "0002", "0003" })
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\" + slot))
                    {
                        object desc = key != null ? key.GetValue("DriverDesc") : null;
                        string name = desc != null ? desc.ToString().Trim() : null;
                        if (string.IsNullOrEmpty(name)) continue;
                        if (firstGpu == null) firstGpu = name;
                        if (name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Radeon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("GeForce", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("RTX", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            dedicatedGpu = name; break;
                        }
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return (_cachedGpuName = dedicatedGpu ?? firstGpu ?? "Graphics Adapter");
        }

        public bool IsGameDvrDisabled()
        {
            if (_cachedGameDvrDisabled.HasValue) return _cachedGameDvrDisabled.Value;
            try
            {
                bool storeOff = false, appOff = true;
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(GameConfigStoreKey))
                    if (key != null && key.GetValue("GameDVR_Enabled") is int) storeOff = ((int)key.GetValue("GameDVR_Enabled") == 0);
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(GameDvrKey))
                    if (key != null && key.GetValue("AppCaptureEnabled") is int) appOff = ((int)key.GetValue("AppCaptureEnabled") == 0);
                return (_cachedGameDvrDisabled = (storeOff && appOff)).Value;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return (_cachedGameDvrDisabled = false).Value; }
        }

        public bool SetGameDvrDisabled(bool disable, out string message)
        {
            try
            {
                int val = disable ? 0 : 1;
                bool ok1 = false, ok2 = false;
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(GameConfigStoreKey)) if (k != null) { k.SetValue("GameDVR_Enabled", val, RegistryValueKind.DWord); ok1 = true; }
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(GameDvrKey)) if (k != null) { k.SetValue("AppCaptureEnabled", val, RegistryValueKind.DWord); ok2 = true; }
                if (!ok1 || !ok2) { _cachedGameDvrDisabled = null; message = "Failed to write Windows GameDVR registry keys."; return false; }
                _cachedGameDvrDisabled = disable;
                message = disable ? "Windows GameDVR background recording disabled (saves GPU encoder cycles)." : "Windows GameDVR restored to standard defaults.";
                return true;
            }
            catch (Exception ex) { _cachedGameDvrDisabled = null; message = "Failed to update GameDVR settings: " + ex.Message; return false; }
        }

        public bool IsWindowsGameModeEnabled()
        {
            if (_cachedGameModeEnabled.HasValue) return _cachedGameModeEnabled.Value;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(GameBarKey))
                    if (key != null && key.GetValue("AutoGameModeEnabled") is int)
                        return (_cachedGameModeEnabled = ((int)key.GetValue("AutoGameModeEnabled") == 1)).Value;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return (_cachedGameModeEnabled = true).Value;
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
            catch (Exception ex) { message = "Failed to update Game Mode: " + ex.Message; return false; }
        }

        public bool IsMmcssOptimized()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(MmcssGamesKey))
                {
                    object sched = key != null ? key.GetValue("Scheduling Category") : null;
                    return sched != null && sched.ToString().Equals("High", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
        }

        private static void SnapshotMmcss(RegistryKey key, string name, out object val, out RegistryValueKind kind)
        {
            val = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            kind = val != null ? key.GetValueKind(name) : RegistryValueKind.Unknown;
        }

        private static void RestoreMmcss(RegistryKey key, string name, object val, RegistryValueKind kind)
        {
            if (val != null) key.SetValue(name, val, kind); else key.DeleteValue(name, false);
        }

        private void ApplyMmcssSystemProfile(bool enable)
        {
            try
            {
                using (RegistryKey pk = Registry.LocalMachine.OpenSubKey(MmcssProfileKey, true))
                {
                    if (pk == null) return;
                    if (enable)
                    {
                        if (!_hasProfileSnapshot)
                        {
                            SnapshotMmcss(pk, "SystemResponsiveness", out _origSystemResponsiveness, out _origSystemResponsivenessKind);
                            SnapshotMmcss(pk, "NetworkThrottlingIndex", out _origNetworkThrottlingIndex, out _origNetworkThrottlingIndexKind);
                            _hasProfileSnapshot = true;
                        }
                        pk.SetValue("SystemResponsiveness", 10, RegistryValueKind.DWord);
                        pk.SetValue("NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord);
                    }
                    else if (_hasProfileSnapshot)
                    {
                        RestoreMmcss(pk, "SystemResponsiveness", _origSystemResponsiveness, _origSystemResponsivenessKind);
                        RestoreMmcss(pk, "NetworkThrottlingIndex", _origNetworkThrottlingIndex, _origNetworkThrottlingIndexKind);
                        _hasProfileSnapshot = false;
                    }
                    else
                    {
                        pk.SetValue("SystemResponsiveness", 20, RegistryValueKind.DWord);
                        pk.SetValue("NetworkThrottlingIndex", 10, RegistryValueKind.DWord);
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine("[SystemTweaks] ApplyMmcssSystemProfile: " + ex.Message); }
        }

        public bool SetMmcssGamingPriority(bool enable, out string message)
        {
            if (!_isAdmin) { message = "Administrator privileges required to update system multimedia profile."; return false; }
            lock (_mmcssLock)
            {
                if (enable && _mmcssApplied) { message = "DirectX & GPU queue priority elevated to High (MMCSS Gaming)."; return true; }
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(MmcssGamesKey, true))
                    {
                        if (key == null) { message = "Administrator privileges required to update system multimedia profile."; return false; }
                        if (enable)
                        {
                            if (!_hasMmcssSnapshot)
                            {
                                SnapshotMmcss(key, "GPU Priority", out _origGpuPriority, out _origGpuPriorityKind);
                                SnapshotMmcss(key, "Priority", out _origPriority, out _origPriorityKind);
                                SnapshotMmcss(key, "Scheduling Category", out _origSchedulingCategory, out _origSchedulingCategoryKind);
                                SnapshotMmcss(key, "SFIO Priority", out _origSfioPriority, out _origSfioPriorityKind);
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
                                RestoreMmcss(key, "GPU Priority", _origGpuPriority, _origGpuPriorityKind);
                                RestoreMmcss(key, "Priority", _origPriority, _origPriorityKind);
                                RestoreMmcss(key, "Scheduling Category", _origSchedulingCategory, _origSchedulingCategoryKind);
                                RestoreMmcss(key, "SFIO Priority", _origSfioPriority, _origSfioPriorityKind);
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
                catch (Exception ex) { message = "Failed to update GPU scheduling priority: " + ex.Message; return false; }
            }
        }

        public void StabilizeAudioEngine()
        {
            try
            {
                MemoryPurgeService.EnumerateProcesses((pid, procName) =>
                {
                    if (!string.Equals(procName, "audiodg", StringComparison.OrdinalIgnoreCase)) return true;
                    try
                    {
                        using (Process p = Process.GetProcessById((int)pid))
                            if (!p.HasExited) { p.PriorityBoostEnabled = true; if (p.PriorityClass == ProcessPriorityClass.Normal) p.PriorityClass = ProcessPriorityClass.AboveNormal; }
                    }
                    catch (Exception ex) { Debug.WriteLine("[SystemTweaks] AudioDG: " + ex.Message); }
                    return true;
                });
            }
            catch (Exception ex) { Debug.WriteLine("[SystemTweaks] StabilizeAudioEngine: " + ex.Message); }
        }

        public string GetHagsStatus()
        {
            if (_cachedHagsStatus != null) return _cachedHagsStatus;
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers"))
                    if (key != null && key.GetValue("HwSchMode") is int && (int)key.GetValue("HwSchMode") == 2)
                        return (_cachedHagsStatus = "Active (Hardware-Accelerated GPU Scheduling)");
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return (_cachedHagsStatus = "Standard / Balanced");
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
            catch (Exception ex) { Debug.WriteLine(ex.Message); }

            try
            {
                bool memReduct = false;
                MemoryPurgeService.EnumerateProcesses((pid, name) =>
                {
                    if (string.Equals(name, "memreduct", StringComparison.OrdinalIgnoreCase)) { memReduct = true; return false; }
                    return true;
                });
                if (memReduct) warnings.Add("memreduct.exe active (trims game Working Set / causes page-fault stutters)");
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }

            if (isEmulator && IsVbsOrHvciEnabled())
                warnings.Add("VBS/HVCI active (forces Hyper-V NEM overhead on BlueStacks)");

            return warnings.Count > 0 ? ("Host bottleneck detected: " + string.Join("; ", warnings) + ".") : null;
        }

        private static bool IsVbsOrHvciEnabled()
        {
            try
            {
                using (RegistryKey dg = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard"))
                    if (dg != null && dg.GetValue("EnableVirtualizationBasedSecurity") is int && (int)dg.GetValue("EnableVirtualizationBasedSecurity") == 1) return true;
                using (RegistryKey hvci = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity"))
                    if (hvci != null && hvci.GetValue("Enabled") is int && (int)hvci.GetValue("Enabled") == 1) return true;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return false;
        }
    }
}
