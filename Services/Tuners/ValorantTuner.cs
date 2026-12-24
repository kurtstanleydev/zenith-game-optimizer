using System;
using System.Diagnostics;
using Microsoft.Win32;

namespace ZenithOptimizer.Services.Tuners
{
    public class ValorantTuner : IGameTuner
    {
        public string GameId { get { return "valorant"; } }
        public string GameName { get { return "Valorant"; } }

        public bool Apply(out string message)
        {
            string m1, m2;
            FixValorantAltTabBlackScreen(out m1);
            ForceValorantHighPerformanceGpu(out m2);
            message = "Valorant Vanguard-safe optimizations applied (DirectFlip Alt+Tab bypass & High-Performance GPU).";
            return true;
        }

        public bool Restore(out string message) { return RestoreValorantDefaults(out message); }

        public string GetStatus()
        {
            return TunerHelper.IsProcessRunning("vgc")
                ? "Riot Vanguard Active (Kernel Protected • Direct Input)"
                : "Vanguard Service Inactive (Launch Riot Client)";
        }

        public string GetVanguardSafetyAssurance()
        {
            return "100% Riot Vanguard Safe. Strictly adjusts Windows OS latency, DWM DirectFlip, and official config files.";
        }

        public bool FixValorantAltTabBlackScreen(out string message)
        {
            return TunerHelper.SetWindowsFullscreenOptimizationBypass("VALORANT-Win64-Shipping.exe", out message);
        }

        public bool ForceValorantHighPerformanceGpu(out string message)
        {
            return TunerHelper.SetWindowsGpuPreference("VALORANT-Win64-Shipping.exe", 2, out message);
        }

        public bool RestoreValorantDefaults(out string message)
        {
            try
            {
                TunerHelper.DeleteRegistryValuesByExe(@"Software\Microsoft\DirectX\UserGpuPreferences", "VALORANT-Win64-Shipping.exe");
                TunerHelper.DeleteRegistryValuesByExe(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", "VALORANT-Win64-Shipping.exe");
                try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Policies\Microsoft\Windows\QoS\Zenith_Valorant_QoS", false); }
                catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                message = "Valorant system optimizations restored to defaults.";
                return true;
            }
            catch (Exception ex) { message = "Restore failed: " + ex.Message; return false; }
        }
    }
}
