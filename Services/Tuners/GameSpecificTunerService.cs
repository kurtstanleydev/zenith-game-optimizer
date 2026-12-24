using System;
using System.Collections.Generic;
using System.IO;
using ZenithOptimizer.Services.Tuners;

namespace ZenithOptimizer.Services
{
    public class GameSpecificTunerService
    {
        public static void ProtectUserKeymaps()
        {
            try
            {
                string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                string userCfgDir = Path.Combine(programData, @"BlueStacks_nxt\Engine\UserData\InputMapper\UserFiles");
                string userCfg = Path.Combine(userCfgDir, "com.mobile.legends.cfg");
                string backupDir = Path.Combine(programData, @"Zenith\KeymapBackups");
                if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
                string backupCfg = Path.Combine(backupDir, "com.mobile.legends.cfg");

                if (File.Exists(userCfg) && new FileInfo(userCfg).Length > 1000) File.Copy(userCfg, backupCfg, true);
                else if (!File.Exists(userCfg) && File.Exists(backupCfg))
                {
                    if (!Directory.Exists(userCfgDir)) Directory.CreateDirectory(userCfgDir);
                    File.Copy(backupCfg, userCfg, true);
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
        }

        public static bool FlushSystemDns(out string message) { return TunerHelper.FlushSystemDns(out message); }
        public static bool SetWindowsGpuPreference(string exe, int pref, out string msg) { return TunerHelper.SetWindowsGpuPreference(exe, pref, out msg); }
        public static bool SetWindowsFullscreenOptimizationBypass(string exe, out string msg) { return TunerHelper.SetWindowsFullscreenOptimizationBypass(exe, out msg); }
        public static bool PinProcessToPhysicalPerformanceCores(string proc, out string msg) { return TunerHelper.PinProcessToPhysicalPerformanceCores(proc, out msg); }
        public static bool IsolateAudioDgThread(out string message) { return TunerHelper.IsolateAudioDgThread(out message); }
        public static string UpdateJsonSetting(string content, string key, object value) { return TunerHelper.UpdateJsonSetting(content, key, value); }
        public static string SerializeFormattedJson(Dictionary<string, object> dict) { return TunerHelper.SerializeFormattedJson(dict); }
        public static string RegexReplaceOrInsert(string content, string key, string value) { return TunerHelper.RegexReplaceOrInsert(content, key, value); }

        public RobloxTuner Roblox { get; private set; }
        public BlueStacksTuner BlueStacks { get; private set; }
        public LeagueTuner League { get; private set; }
        public ValorantTuner Valorant { get; private set; }
        public TekkenTuner Tekken { get; private set; }
        public OtherGamesTuner OtherGames { get; private set; }
        public WutheringWavesTuner WutheringWaves { get; private set; }

        public GameSpecificTunerService() : this(new BlueStacksOptimizer()) { }

        public GameSpecificTunerService(BlueStacksOptimizer bs, TimerResolutionEngine t = null, SystemTweaksService s = null, MemoryPurgeService m = null, NetworkOptimizer n = null)
        {
            Roblox = new RobloxTuner();
            BlueStacks = new BlueStacksTuner(bs);
            League = new LeagueTuner();
            Valorant = new ValorantTuner();
            Tekken = new TekkenTuner();
            OtherGames = new OtherGamesTuner();
            WutheringWaves = new WutheringWavesTuner();
        }

        public IGameTuner GetTuner(string gameId)
        {
            if (string.IsNullOrEmpty(gameId)) return null;
            switch (gameId.ToLowerInvariant())
            {
                case "roblox": return Roblox;
                case "bluestacks": case "mlbb": return BlueStacks;
                case "league": case "lol": return League;
                case "valorant": case "valo": return Valorant;
                case "tekken": case "tekken7": case "tekken8": return Tekken;
                case "wuwa": case "wutheringwaves": case "wuthering_waves": return WutheringWaves;
                default: return OtherGames;
            }
        }

        // Active UI & ProcessMonitor facade delegates
        public bool ForceBlueStacksHighPerformanceGpu(out string m) { return BlueStacks.ForceBlueStacksHighPerformanceGpu(out m); }
        public bool ElevateBlueStacksIoPriority(out string m) { return BlueStacks.ElevateBlueStacksIoPriority(out m); }
        public bool ApplyRobloxZeroDrawbackPerformanceSuite(out string m) { return Roblox.ApplyRobloxZeroDrawbackPerformanceSuite(out m); }
        public bool RestoreRobloxZeroDrawbackPerformanceSuite(out string m) { return Roblox.RestoreRobloxZeroDrawbackPerformanceSuite(out m); }
        public bool IsRobloxZeroDrawbackPerformanceSuiteActive() { return Roblox.IsRobloxZeroDrawbackPerformanceSuiteActive(); }
        public bool EnableNativeFpsDisplay(out string m) { return Roblox.EnableNativeFpsDisplay(out m); }
        public bool UnlockStorageHuntersRenderDistance(out string m) { return Roblox.UnlockStorageHuntersRenderDistance(out m); }
        public bool RestoreRobloxRenderDistance(out string m) { return Roblox.RestoreRobloxRenderDistance(out m); }
        public bool IsStorageHuntersRenderDistanceUnlocked() { return Roblox.IsStorageHuntersRenderDistanceUnlocked(); }
        public bool EnforceDiscreteGpuForRoblox(out string m) { return Roblox.EnforceDiscreteGpuForRoblox(out m); }
        public bool ElevateRobloxCpuPriority(out string m) { return Roblox.ElevateRobloxCpuPriority(out m); }
        public bool DisableRobloxPowerThrottling(out string m) { return Roblox.DisableRobloxPowerThrottling(out m); }
        public bool OptimizeLeagueGameConfig(out string m) { return League.OptimizeLeagueGameConfig(out m); }
        public bool FixValorantAltTabBlackScreen(out string m) { return Valorant.FixValorantAltTabBlackScreen(out m); }
        public string GetVanguardSafetyAssurance() { return Valorant.GetVanguardSafetyAssurance(); }
        public bool LockTekken60FpsFramePacing(out string m) { return Tekken.LockTekken60FpsFramePacing(out m); }
        public bool MinimiseDpcLatency(out string m) { return Tekken.MinimiseDpcLatency(out m); }
        public bool ForceDedicatedGpuForGame(string exe, out string m) { return OtherGames.ForceDedicatedGpuForGame(exe, out m); }
        public bool FlushDnsForOnlineMatch(out string m) { return OtherGames.FlushDnsForOnlineMatch(out m); }
        public bool EnforceRawMouseInputPacing(out string m) { return ProcessTunerHelper.EnforceRawMouseInputPacing(out m); }
        public bool RestoreMouseInputPacing(out string m) { return ProcessTunerHelper.RestoreMouseInputPacing(out m); }
        public bool DisableProcessPowerThrottling(string exe, out string m) { return ProcessTunerHelper.DisableProcessPowerThrottling(exe, out m); }
        public bool ApplyWuWaEngineIniTuning(out string m) { return WutheringWaves.ApplyWuWaEngineIniTuning(out m); }
        public bool RestoreWuWaEngineIniTuning(out string m) { return WutheringWaves.RestoreWuWaEngineIniTuning(out m); }
        public bool IsWuWaEngineIniTuned() { return WutheringWaves.IsWuWaEngineIniTuned(); }
        public bool EnforceDiscreteGpuForWuWa(out string m) { return WutheringWaves.EnforceDiscreteGpuForWuWa(out m); }
        public bool DisableWuWaFullscreenOptimizations(out string m) { return WutheringWaves.DisableWuWaFullscreenOptimizations(out m); }
        public bool IsWuWaGpuPreferenceActive() { return WutheringWaves.IsWuWaGpuPreferenceActive(); }
        public bool IsWuWaFullscreenOptDisabled() { return WutheringWaves.IsWuWaFullscreenOptDisabled(); }
        public bool ApplyWuWaZeroDrawbackSuite(out string m) { return WutheringWaves.ApplyWuWaZeroDrawbackSuite(out m); }
        public bool RestoreWuWaZeroDrawbackSuite(out string m) { return WutheringWaves.RestoreWuWaZeroDrawbackSuite(out m); }
        public bool IsWuWaZeroDrawbackSuiteActive() { return WutheringWaves.IsWuWaZeroDrawbackSuiteActive(); }
    }
}
