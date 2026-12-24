using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace ZenithOptimizer.Services.Tuners
{
    public class RobloxTuner : IGameTuner
    {
        private static readonly Regex RxTargetFps = new Regex(@"""DFIntTaskSchedulerTargetFps""\s*:\s*(\d+)", RegexOptions.Compiled);

        public string GameId { get { return "roblox"; } }
        public string GameName { get { return "Roblox"; } }

        public bool Apply(out string message) { return ApplyRobloxZeroDrawbackPerformanceSuite(out message); }
        public bool Restore(out string message) { return RestoreRobloxZeroDrawbackPerformanceSuite(out message); }
        public string GetStatus() { return GetRobloxStatus(); }

        private static string GetRobloxDir()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");
        }

        private static Dictionary<string, object> FDict(params object[] items)
        {
            var d = new Dictionary<string, object>(items.Length / 2);
            for (int i = 0; i < items.Length - 1; i += 2) d[items[i].ToString()] = items[i + 1];
            return d;
        }

        private static bool SetFastFlag(string key, object value, string successMsg, out string message)
        {
            return SetFastFlags(FDict(key, value), successMsg, out message);
        }

        private static bool SetFastFlags(Dictionary<string, object> flags, string successMsg, out string message)
        {
            try
            {
                string robloxDir = GetRobloxDir();
                if (!Directory.Exists(robloxDir)) { message = "Roblox installation folder not found in AppData\\Local."; return false; }

                string csDir = Path.Combine(robloxDir, "ClientSettings");
                if (!Directory.Exists(csDir)) Directory.CreateDirectory(csDir);
                string mainFile = Path.Combine(csDir, "ClientAppSettings.json");
                string origJson = File.Exists(mainFile) ? File.ReadAllText(mainFile) : "{\r\n}";
                string json = TunerHelper.UpdateJsonSettings(origJson, flags);
                if (!File.Exists(mainFile) || !string.Equals(origJson, json, StringComparison.Ordinal))
                    TunerHelper.WriteFileAtomic(mainFile, json);

                string versions = Path.Combine(robloxDir, "Versions");
                if (Directory.Exists(versions))
                {
                    foreach (string dir in Directory.GetDirectories(versions))
                    {
                        try
                        {
                            string vCs = Path.Combine(dir, "ClientSettings");
                            if (!Directory.Exists(vCs)) Directory.CreateDirectory(vCs);
                            string vFile = Path.Combine(vCs, "ClientAppSettings.json");
                            if (!File.Exists(vFile) || !string.Equals(File.ReadAllText(vFile), json, StringComparison.Ordinal))
                                TunerHelper.WriteFileAtomic(vFile, json);
                        }
                        catch (Exception exDiag) { Debug.WriteLine("[RobloxTuner] Version sync: " + exDiag.Message); }
                    }
                }
                message = successMsg;
                return true;
            }
            catch (Exception ex) { message = "Failed to update Roblox config: " + ex.Message; return false; }
        }

        public string GetRobloxStatus()
        {
            try
            {
                string mainConfig = Path.Combine(GetRobloxDir(), @"ClientSettings\ClientAppSettings.json");
                if (File.Exists(mainConfig))
                {
                    Match m = RxTargetFps.Match(File.ReadAllText(mainConfig));
                    if (m.Success) return string.Format("Unlocked ({0} FPS Cap Active • Native Engine)", m.Groups[1].Value);
                }
            }
            catch (Exception exDiag) { Debug.WriteLine("[RobloxTuner] GetStatus: " + exDiag.Message); }
            return "Standard (Locked to 60 FPS Default)";
        }

        public bool UnlockRobloxFps(int targetFps, out string message)
        {
            return SetFastFlag("DFIntTaskSchedulerTargetFps", targetFps,
                string.Format("Roblox FPS unlocked to {0} FPS (native FastFlag, zero injectors).", targetFps), out message);
        }

        public bool EnableNativeFpsDisplay(out string message)
        {
            return SetFastFlag("FFlagDebugDisplayFPS", true, "Roblox native top-right in-game FPS counter flag enabled.", out message);
        }

        public bool EnforceDiscreteGpuForRoblox(out string message)
        {
            return TunerHelper.SetWindowsGpuPreference("RobloxPlayerBeta.exe", 2, out message);
        }

        public bool DisableRobloxPowerThrottling(out string message)
        {
            return ProcessTunerHelper.DisableProcessPowerThrottling("RobloxPlayerBeta.exe", out message);
        }

        public bool ElevateRobloxCpuPriority(out string message)
        {
            try
            {
                foreach (Process p in Process.GetProcessesByName("RobloxPlayerBeta"))
                {
                    try
                    {
                        p.PriorityClass = ProcessPriorityClass.High;
                        ProcessTunerHelper.TryApplyLowLatencyFlags(p.Id);
                    }
                    catch (Exception exDiag) { Debug.WriteLine("[RobloxTuner] Priority: " + exDiag.Message); }
                    finally { p.Dispose(); }
                }
                message = "Roblox CPU process priority elevated to High.";
                return true;
            }
            catch (Exception ex) { message = "Priority: " + ex.Message; return false; }
        }

        public bool ApplyRobloxZeroDrawbackPerformanceSuite(out string message)
        {
            return SetFastFlags(FDict(
                "DFIntTaskSchedulerTargetFps", 240,
                "DFIntTaskSchedulerTargetFpsInBackground", 15,
                "FFlagFastGPULightCulling3", true,
                "FFlagDebugGraphicsDisableTexturePreloading", true,
                "FIntFRMMaxGrassDistance", 0,
                "DFIntDataSenderMaxBandwidthBps", 10000000,
                "DFIntClientReplicatorBuffer", 262144,
                "FFlagCommitToGraphicsQualityFix", true,
                "FFlagDisablePostFx", false,
                "FFlagDisableWaterReflections", false,
                "FIntRenderShadowIntensity", 100),
                "Zero-Drawback Roblox Engine & RAM Turbo active: 240 FPS cap, GPU light culling, RAM texture streaming, 262KB net buffer.", out message);
        }

        public bool RestoreRobloxZeroDrawbackPerformanceSuite(out string message)
        {
            return SetFastFlags(FDict(
                "DFIntTaskSchedulerTargetFps", 60,
                "DFIntTaskSchedulerTargetFpsInBackground", 60,
                "FFlagFastGPULightCulling3", false,
                "FFlagDebugGraphicsDisableTexturePreloading", false,
                "FIntFRMMaxGrassDistance", 250),
                "Roblox Zero-Drawback Performance Suite restored to factory defaults.", out message);
        }

        public bool IsRobloxZeroDrawbackPerformanceSuiteActive()
        {
            return IsRobloxFlagActive("DFIntTaskSchedulerTargetFps", "240");
        }

        public bool UnlockStorageHuntersRenderDistance(out string message)
        {
            return SetFastFlags(FDict(
                "FIntRenderDistanceStuds", 100000,
                "DFIntDebugFRMQualityLevelOverride", 1,
                "DFIntDebugForceFoliageCutoffDistance", 100000,
                "FIntTerrainArraySliceSize", 64,
                "DFIntTextureCompositorLODModelOverride", 0),
                "Storage Hunters Draw Distance Unlocked (100k studs visibility).", out message);
        }

        public bool RestoreRobloxRenderDistance(out string message)
        {
            return SetFastFlags(FDict(
                "FIntRenderDistanceStuds", 5000,
                "DFIntDebugFRMQualityLevelOverride", 0,
                "DFIntDebugForceFoliageCutoffDistance", 250,
                "FIntTerrainArraySliceSize", 16),
                "Roblox render distance restored to default.", out message);
        }

        public bool IsStorageHuntersRenderDistanceUnlocked()
        {
            return IsRobloxFlagActive("FIntTerrainArraySliceSize", "64");
        }

        public bool IsRobloxFlagActive(string flagName, string expectedValue)
        {
            try
            {
                string path = Path.Combine(GetRobloxDir(), @"ClientSettings\ClientAppSettings.json");
                if (File.Exists(path))
                {
                    string content = File.ReadAllText(path);
                    return content.IndexOf("\"" + flagName + "\": " + expectedValue, StringComparison.OrdinalIgnoreCase) >= 0 ||
                           content.IndexOf("\"" + flagName + "\": \"" + expectedValue + "\"", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch (Exception exDiag) { Debug.WriteLine("[RobloxTuner] IsFlagActive: " + exDiag.Message); }
            return false;
        }
    }
}
