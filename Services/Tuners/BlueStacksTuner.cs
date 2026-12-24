using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ZenithOptimizer.Services.Tuners
{
    public class BlueStacksTuner : IGameTuner
    {
        private const uint PF_VIRT_FIRMWARE_ENABLED = 21;
        [DllImport("kernel32.dll")]
        private static extern bool IsProcessorFeaturePresent(uint processorFeature);

        private readonly BlueStacksOptimizer _optimizer;
        private static readonly object _virtCacheLock = new object();
        private static bool _virtChecked;
        private static bool _cachedVirtEnabled;
        private static string _cachedVirtDetails;

        public string GameId { get { return "bluestacks"; } }
        public string GameName { get { return "BlueStacks 5 & MLBB"; } }

        public BlueStacksTuner(BlueStacksOptimizer optimizer = null)
        {
            _optimizer = optimizer ?? new BlueStacksOptimizer();
        }

        public bool Apply(out string message) { return _optimizer.OptimizeForMobileLegends(out message); }
        public bool Restore(out string message) { return _optimizer.RestoreConfig(out message); }

        public string GetStatus()
        {
            return (_optimizer != null && _optimizer.IsInstalled()) ? _optimizer.AnalyzeConfiguration() : "BlueStacks not detected";
        }

        public bool CheckHardwareVirtualization(out bool isEnabled, out string details)
        {
            lock (_virtCacheLock)
            {
                if (_virtChecked) { isEnabled = _cachedVirtEnabled; details = _cachedVirtDetails; return true; }
            }

            isEnabled = false;
            try
            {
                bool hypervisorActive = false;
                try
                {
                    using (RegistryKey dg = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\DeviceGuard"))
                        if (dg != null && dg.GetValue("EnableVirtualizationBasedSecurity") is int && (int)dg.GetValue("EnableVirtualizationBasedSecurity") == 1)
                            hypervisorActive = true;
                    if (!hypervisorActive)
                        using (RegistryKey hv = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Virtualization"))
                            if (hv != null) hypervisorActive = true;
                }
                catch (Exception exDiag) { Debug.WriteLine("[BlueStacksTuner] Hypervisor check: " + exDiag.Message); }

                if (hypervisorActive)
                {
                    isEnabled = true;
                    details = "Hardware Virtualization (VT-x/AMD-V) Enabled (Hypervisor Active)";
                }
                else
                {
                    isEnabled = IsProcessorFeaturePresent(PF_VIRT_FIRMWARE_ENABLED);
                    details = isEnabled
                        ? "Hardware Virtualization (VT-x/AMD-V) Enabled"
                        : "Hardware Virtualization Disabled in BIOS (Enable VT-x/SVM for 3x faster BlueStacks)";
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[BlueStacksTuner] VT-x check: " + ex.Message);
                details = "Could not query CPU virtualization state.";
            }

            lock (_virtCacheLock)
            {
                _cachedVirtEnabled = isEnabled;
                _cachedVirtDetails = details;
                _virtChecked = true;
            }
            return true;
        }

        public bool ForceBlueStacksHighPerformanceGpu(out string message)
        {
            return TunerHelper.SetWindowsGpuPreference(@"C:\Program Files\BlueStacks_nxt\HD-Player.exe", 2, out message);
        }

        public bool ElevateBlueStacksIoPriority(out string message)
        {
            return ProcessTunerHelper.SetProcessIoPriority("HD-Player.exe", 2, out message);
        }
    }
}
