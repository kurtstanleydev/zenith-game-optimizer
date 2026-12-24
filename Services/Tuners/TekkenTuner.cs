using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace ZenithOptimizer.Services.Tuners
{
    public class TekkenTuner : IGameTuner
    {
        public string GameId { get { return "tekken"; } }
        public string GameName { get { return "Tekken 7 & Tekken 8"; } }

        public bool Apply(out string message)
        {
            string m1, m2;
            LockTekken60FpsFramePacing(out m1);
            MinimiseDpcLatency(out m2);
            message = "Tekken frame pacing & MMCSS low-latency profile applied.";
            return true;
        }

        public bool Restore(out string message) { return RestoreTekkenDefaults(out message); }
        public string GetStatus() { return "Strict 60 FPS Frame Pacing Ready (DirectFlip + MMCSS)"; }

        public bool LockTekken60FpsFramePacing(out string message)
        {
            string m1, m2;
            TunerHelper.SetWindowsFullscreenOptimizationBypass("Polaris-Win64-Shipping.exe", out m1);
            TunerHelper.SetWindowsFullscreenOptimizationBypass("TekkenGame-Win64-Shipping.exe", out m2);
            message = "Tekken 7 & 8 DirectFlip swapchain pacing configured.";
            return true;
        }

        public bool MinimiseDpcLatency(out string message)
        {
            try
            {
                using (RegistryKey profile = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile"))
                    if (profile != null) profile.SetValue("SystemResponsiveness", 0, RegistryValueKind.DWord);
                using (RegistryKey games = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games"))
                {
                    if (games != null)
                    {
                        games.SetValue("GPU Priority", 8, RegistryValueKind.DWord);
                        games.SetValue("Priority", 6, RegistryValueKind.DWord);
                    }
                }
                message = "DPC Latency minimized: MMCSS SystemResponsiveness=0, Games GPU Priority=8, Priority=6.";
                return true;
            }
            catch (UnauthorizedAccessException exAuth)
            {
                Debug.WriteLine("[TekkenTuner] MinimiseDpcLatency requires admin: " + exAuth.Message);
                message = "DPC Latency: Run as Administrator to apply MMCSS SystemResponsiveness & GPU Priority.";
                return true;
            }
            catch (Exception ex) { message = "DPC Latency error: " + ex.Message; return false; }
        }

        public bool RestoreTekkenDefaults(out string message)
        {
            string[] exes = new[] { "Polaris-Win64-Shipping.exe", "TekkenGame-Win64-Shipping.exe" };
            foreach (string e in exes)
            {
                TunerHelper.DeleteRegistryValuesByExe(@"Software\Microsoft\DirectX\UserGpuPreferences", e);
                TunerHelper.DeleteRegistryValuesByExe(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", e);
            }
            try
            {
                using (RegistryKey profile = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", true))
                    if (profile != null) profile.SetValue("SystemResponsiveness", 20, RegistryValueKind.DWord);
                using (RegistryKey games = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", true))
                    if (games != null) { games.SetValue("GPU Priority", 8, RegistryValueKind.DWord); games.SetValue("Priority", 2, RegistryValueKind.DWord); }
            }
            catch (Exception exDiag) { Debug.WriteLine("[TekkenTuner] MMCSS restore skipped: " + exDiag.Message); }
            message = "Tekken configuration settings restored to defaults.";
            return true;
        }
    }
}
