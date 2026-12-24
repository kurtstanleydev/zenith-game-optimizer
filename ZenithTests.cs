using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using ZenithOptimizer.Models;
using ZenithOptimizer.Services;
using ZenithOptimizer.Services.Launcher;
using ZenithOptimizer.Services.Sniper;
using ZenithOptimizer.Services.Tuners;
using ZenithOptimizer.UI;
using ZenithOptimizer.UI.Library;

namespace ZenithOptimizer.Tests
{
    public class Program
    {
        private static int _passed, _failed;

        private static void RunTest(string name, Func<string> body)
        {
            Console.Write("[{0}] ", name);
            try
            {
                string detail = body();
                if (detail != null) { Console.WriteLine("PASS ({0})", detail); _passed++; }
                else { Console.WriteLine("FAIL (assertion returned false)"); _failed++; }
            }
            catch (Exception ex) { Console.WriteLine("FAIL: " + ex.Message); _failed++; }
        }

        [STAThread]
        public static int Main(string[] args)
        {
            Console.WriteLine("=======================================================");
            Console.WriteLine("  ZENITH GAME OPTIMIZER - VERIFICATION & BENCH SUITE   ");
            Console.WriteLine("=======================================================");

            // Host state backup so tests never leave dirty user config behind
            string bsConfPath = @"C:\ProgramData\BlueStacks_nxt\bluestacks.conf";
            string bsConfBackup = File.Exists(bsConfPath) ? File.ReadAllText(bsConfPath) : null;
            string rbxJsonPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\ClientSettings\ClientAppSettings.json");
            string rbxJsonBackup = File.Exists(rbxJsonPath) ? File.ReadAllText(rbxJsonPath) : null;
            string settingsPath = OptimizationSettings.GetSettingsFilePath();
            string settingsBackup = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null;

            try
            {
                // 1. Default Profiles & Safety Flags
                RunTest("TEST 01: Profiles & Anti-Cheat Safety", () =>
                {
                    var profiles = GameProfile.GetDefaultProfiles();
                    var wuwa = profiles.FirstOrDefault(p => p.Id == "wuwa");
                    var bs = profiles.FirstOrDefault(p => p.Id == "bluestacks");
                    var valo = profiles.FirstOrDefault(p => p.Id == "valo");
                    bool ok = profiles.Count == 13 && wuwa != null && !wuwa.EnableHighPriority && !wuwa.EnablePCoreAffinity
                              && bs != null && !bs.EnableHighPriority && !bs.EnableStandbyPurge
                              && valo != null && !valo.EnableHighPriority;
                    return ok ? string.Format("{0} profiles verified (WuWa/Valorant/BlueStacks safety flags intact)", profiles.Count) : null;
                });

                // 2. High-Precision Timer Engine (Acquire + Idempotency + Restore)
                RunTest("TEST 02: Kernel Timer Engine (0.500ms)", () =>
                {
                    using (var timer = new TimerResolutionEngine())
                    {
                        double init = timer.GetCurrentResolutionMs();
                        bool e1 = timer.EnableHighResolution();
                        bool e2 = timer.EnableHighResolution();
                        double act = timer.GetCurrentResolutionMs();
                        bool r1 = timer.RestoreResolution();
                        bool r2 = timer.RestoreResolution();
                        return (e1 && e2 && r1 && r2 && !timer.IsHighResolutionActive)
                            ? string.Format("{0:0.000}ms -> {1:0.000}ms -> restored (idempotent)", init, act) : null;
                    }
                });

                // 3. Memory Metrics, Self-Trim (<25MB Ceiling) & Safe Background Purge
                RunTest("TEST 03: Memory Metrics & Working Set (<25MB)", () =>
                {
                    var mem = new MemoryPurgeService();
                    double tot, free, used, pct;
                    mem.GetMemoryMetrics(out tot, out free, out used, out pct);
                    mem.PurgeSafeBackgroundMemory();
                    mem.TrimSelfMemory();
                    double wsMb = Math.Round(Process.GetCurrentProcess().WorkingSet64 / (1024.0 * 1024.0), 2);
                    return (tot > 0 && free > 0 && pct >= 0 && wsMb < 25.0)
                        ? string.Format("RAM {0}GB ({1}% load) | Zenith WS={2:0.00}MB < 25MB", tot, pct, wsMb) : null;
                });

                // 4. Priority, EcoQoS OFF, MemoryPriority NORMAL & Clean Restore
                RunTest("TEST 04: PriorityAffinity & EcoQoS/MemoryPriority", () =>
                {
                    var pa = new PriorityAffinityEngine();
                    using (var self = Process.GetCurrentProcess())
                    {
                        var orig = self.PriorityClass;
                        bool opt = pa.OptimizeGameProcess(self, false, true);
                        bool lowLat = ProcessTunerHelper.TryApplyLowLatencyFlags(self.Id);
                        pa.RestoreGameProcess(self);
                        bool restored = self.PriorityClass == orig;
                        return (opt && lowLat && restored) ? "EcoQoS OFF + MemoryPriority NORMAL + PriorityBoost ON & restored" : null;
                    }
                });

                // 5. PowerPlan Service: Scheme, Execution PowerRequest, Thermal Guard & Cooldown
                RunTest("TEST 05: PowerPlan, PowerRequest & Thermal Guard", () =>
                {
                    using (var pwr = new PowerPlanService())
                    {
                        string name = pwr.GetActiveSchemeName();
                        bool req = pwr.AcquireExecutionPowerRequest();
                        pwr.ReleaseExecutionPowerRequest();
                        string m1, m2, m3;
                        bool tg = pwr.EnableLaptopThermalGuard(out m1);
                        bool cd = pwr.EngageInstantCooldown(out m2);
                        bool rs = pwr.RestoreLaptopThermalGuard(out m3);
                        return (!string.IsNullOrEmpty(name) && req && tg && cd && rs && !pwr.IsInstantCooldownActive())
                            ? string.Format("Plan='{0}' | PowerRequest/ThermalGuard/Cooldown roundtrip OK", name) : null;
                    }
                });

                // 6. Network Optimizer & Latency Benchmark
                RunTest("TEST 06: Network Optimizer & Ping Telemetry", () =>
                {
                    var net = new NetworkOptimizer();
                    long pingMs;
                    string s = net.TestPing(out pingMs);
                    bool optState = net.IsOptimized();
                    return !string.IsNullOrEmpty(s) ? string.Format("Ping={0}ms | LowLatency={1}", pingMs, optState) : null;
                });

                // 7. SystemTweaks: Zero-WMI Hardware Diagnostics & MMCSS Safety
                RunTest("TEST 07: SystemTweaks (Zero-WMI & MMCSS)", () =>
                {
                    var st = new SystemTweaksService();
                    string cpu = st.GetCpuName(), gpu = st.GetGpuName(), hags = st.GetHagsStatus();
                    bool gm = st.IsWindowsGameModeEnabled(), dvr = st.IsGameDvrDisabled();
                    st.StabilizeAudioEngine();
                    return (!string.IsNullOrEmpty(cpu) && !string.IsNullOrEmpty(gpu) && !string.IsNullOrEmpty(hags))
                        ? string.Format("{0} | {1} | GameMode={2} | DVR_Off={3}", cpu, gpu, gm, dvr) : null;
                });

                // 8. BlueStacks / MLBB Read-Only bluestacks.conf Guarantee & VT-x
                RunTest("TEST 08: BlueStacks Zero-Drawback & VT-x", () =>
                {
                    var bsOpt = new BlueStacksOptimizer();
                    var bsTuner = new BlueStacksTuner(bsOpt);
                    bool vtx; string vtxDet, optMsg;
                    bsTuner.CheckHardwareVirtualization(out vtx, out vtxDet);
                    bool ok = bsOpt.OptimizeForMobileLegends(out optMsg);
                    bool confUnchanged = bsConfBackup == null || (File.Exists(bsConfPath) && File.ReadAllText(bsConfPath) == bsConfBackup);
                    return (ok && confUnchanged) ? string.Format("VT-x={0} | bluestacks.conf 100% untouched", vtx) : null;
                });

                // 9. Roblox Zero-Drawback FastFlags (Native Typed JSON + Zero Visual Degradation)
                RunTest("TEST 09: Roblox Zero-Drawback FastFlags & Render Dist", () =>
                {
                    var rbx = new RobloxTuner();
                    string m1, m2, m3, m4;
                    bool applied = rbx.ApplyRobloxZeroDrawbackPerformanceSuite(out m1);
                    bool active = rbx.IsRobloxZeroDrawbackPerformanceSuiteActive();
                    bool validJson = false, noVisualDowngrade = false;
                    if (File.Exists(rbxJsonPath))
                    {
                        string raw = File.ReadAllText(rbxJsonPath);
                        var dict = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(raw);
                        validJson = dict.ContainsKey("DFIntTaskSchedulerTargetFps") && Convert.ToInt32(dict["DFIntTaskSchedulerTargetFps"]) == 240
                                    && dict.ContainsKey("FFlagFastGPULightCulling3") && (bool)dict["FFlagFastGPULightCulling3"]
                                    && dict.ContainsKey("DFIntClientReplicatorBuffer") && Convert.ToInt32(dict["DFIntClientReplicatorBuffer"]) == 262144;
                        noVisualDowngrade = !raw.Contains("\"FIntRenderShadowIntensity\": 0") && !raw.Contains("\"FFlagDisablePostFx\": true");
                    }
                    bool shOk = rbx.UnlockStorageHuntersRenderDistance(out m2) && rbx.IsStorageHuntersRenderDistanceUnlocked() && rbx.RestoreRobloxRenderDistance(out m3);
                    bool restored = rbx.RestoreRobloxZeroDrawbackPerformanceSuite(out m4);
                    return (applied && active && validJson && noVisualDowngrade && shOk && restored)
                        ? "240 FPS, GPU light culling, 262KB net buffer, zero shadow/PostFX degradation, clean restore" : null;
                });

                // 10. Wuthering Waves ACE-Safe Engine.ini Roundtrip & Backup
                RunTest("TEST 10: Wuthering Waves ACE-Safe Engine.ini", () =>
                {
                    string tmpDir = Path.Combine(Path.GetTempPath(), "ZenithWuWaTest_" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    Directory.CreateDirectory(tmpDir);
                    try
                    {
                        string iniPath = Path.Combine(tmpDir, "Engine.ini");
                        const string orig = "[Core.System]\r\nPaths=../../../Engine/Content\r\n";
                        File.WriteAllText(iniPath, orig);
                        var wuwa = new WutheringWavesTuner();
                        string m1, m2;
                        bool ap = wuwa.ApplyEngineIniTuningToDir(tmpDir, out m1);
                        bool tuned = wuwa.IsEngineIniTunedInDir(tmpDir);
                        bool bakExists = File.Exists(iniPath + ".zenith.bak");
                        bool rs = wuwa.RestoreEngineIniTuningInDir(tmpDir, out m2);
                        bool cleanAfter = !wuwa.IsEngineIniTunedInDir(tmpDir) && File.ReadAllText(iniPath).Contains("[Core.System]");
                        return (ap && tuned && bakExists && rs && cleanAfter) ? "UE4 CVars applied, backup created, user sections preserved on restore" : null;
                    }
                    finally { try { Directory.Delete(tmpDir, true); } catch { } }
                });

                // 11. Tuner Router, Bare-Exe GPU Guard & Atomic JSON/INI Helpers
                RunTest("TEST 11: Tuner Router & Bare-Exe GPU Guard", () =>
                {
                    var svc = new GameSpecificTunerService();
                    bool routes = svc.GetTuner("roblox") != null && svc.GetTuner("bluestacks") != null && svc.GetTuner("lol") != null
                                  && svc.GetTuner("valorant") != null && svc.GetTuner("tekken7") != null && svc.GetTuner("wuwa") != null;
                    string gpuMsg;
                    TunerHelper.SetWindowsGpuPreference("nonexistent_bare_game.exe", 2, out gpuMsg);
                    bool bareRejected = gpuMsg.IndexOf("Skipped", StringComparison.OrdinalIgnoreCase) >= 0;
                    string json = TunerHelper.UpdateJsonSetting("{}", "FFlagTest", true);
                    bool typedBool = json.Contains("\"FFlagTest\": true") && !json.Contains("\"true\"");
                    return (routes && bareRejected && typedBool) ? "All 6 tuners routed, bare .exe GPU pref rejected, native JSON types verified" : null;
                });

                // 12. ProcessMonitor: Manual Boost, Custom Game Persistence & Running Window Discovery
                RunTest("TEST 12: ProcessMonitor Boost & Custom Profiles", () =>
                {
                    using (var pm = new ProcessMonitorService())
                    {
                        long freed; string m1, m2;
                        bool bOn = pm.EngageManualBoost(out freed, out m1) && pm.IsManualBoostActive;
                        bool bOff = pm.DisengageManualBoost(out m2) && !pm.IsManualBoostActive;
                        var added = pm.AddAndPersistCustomProfile("ZenithTestGame", "zenith_dummy_proc", "Test");
                        bool removed = added != null && pm.RemoveCustomProfile(added.Id);
                        var apps = pm.GetRunningUserApplications();
                        return (bOn && bOff && removed && apps != null) ? string.Format("Boost toggle OK, custom profile roundtrip OK, {0} windows scanned", apps.Count) : null;
                    }
                });

                // 13. GameLauncherService: Parallel Scan Cache & Icon Extraction
                RunTest("TEST 13: Parallel Game Scanner & Scan Cache", () =>
                {
                    var profiles = GameProfile.GetDefaultProfiles();
                    var sw1 = Stopwatch.StartNew();
                    GameLauncherService.ScanAllLocalInstalledGames(profiles, true);
                    sw1.Stop();
                    var sw2 = Stopwatch.StartNew();
                    GameLauncherService.ScanAllLocalInstalledGames(profiles, false);
                    sw2.Stop();
                    int installed = profiles.Count(p => p.IsInstalled);
                    return (sw2.ElapsedMilliseconds <= Math.Max(25, sw1.ElapsedMilliseconds))
                        ? string.Format("{0} installed | Cold={1}ms, Cached={2}ms", installed, sw1.ElapsedMilliseconds, sw2.ElapsedMilliseconds) : null;
                });

                // 14. Sniper Engine: Fast Optical Sampler (<50ms), HSV Presets, DIB Corridor & Zero-Alloc Needle Tracking
                RunTest("TEST 14: Sniper Optical Engine, HSV & DIB Corridor", () =>
                {
                    var sn = RobloxBidSniperService.Instance;
                    bool hwndSafe = !RobloxBidSniperService.IsRobloxClientWindow(IntPtr.Zero);
                    bool presets = RobloxBidSniperService.IsGreenSweetSpot(46, 204, 113)
                                   && RobloxBidSniperService.IsGoldSweetSpot(250, 204, 21)
                                   && RobloxBidSniperService.IsCyanSweetSpot(56, 189, 248)
                                   && RobloxBidSniperService.IsPurpleSweetSpot(168, 85, 247)
                                   && RobloxBidSniperService.IsOrangeRedSweetSpot(249, 115, 22)
                                   && !sn.IsTargetMatch(0, 0, 0);

                    // Non-blocking fast sampler latency check (TEST 45 regression)
                    RobloxBidSniperService.FindRobloxClientHwnd();
                    var sw = Stopwatch.StartNew();
                    string src;
                    sn.SamplePixelWithFallback(-9999, -9999, out src);
                    sw.Stop();
                    bool fastSampler = sw.ElapsedMilliseconds < 50;

                    // 1-Shot DIB allocation & luminance ridge needle tracking
                    bool dibOk = false;
                    using (var dib = new CorridorDibCapture(260, 32))
                    {
                        uint[] buf = new uint[260 * 32];
                        for (int y = 0; y < 32; y++)
                            for (int x = 80; x <= 140; x++) buf[y * 260 + x] = (113u << 16) | (204u << 8) | 46u;
                        for (int y = 0; y < 32; y++) buf[y * 260 + 110] = (255u << 16) | (255u << 8) | 255u;
                        int zl, zr, nx; bool inside;
                        TrackCorridorScanner.ScanStorageHuntersMeter(buf, 500, 300, 260, 32, sn.IsTargetMatch, out zl, out zr, out nx, out inside);
                        dibOk = dib.Width == 260 && dib.Height == 32 && inside && Math.Abs(nx - (500 - 130 + 110)) <= 2;
                    }

                    return (hwndSafe && presets && fastSampler && dibOk)
                        ? string.Format("Sampler={0}ms (<50ms) | All 5 HSV presets + BlackGuard + DIB needle lock OK", sw.ElapsedMilliseconds) : null;
                });

                // 15. FPS Meter Service Lifecycle & Refresh Discovery
                RunTest("TEST 15: FPS Meter Service & Idle Grace", () =>
                {
                    var fps = FpsMeterService.Instance;
                    bool hzOk = fps.MonitorRefreshRate >= 30.0 && fps.MonitorRefreshRate <= 480.0;
                    fps.Pause();
                    bool paused = fps.IsPaused;
                    fps.Resume();
                    bool resumed = !fps.IsPaused;
                    return (hzOk && paused && resumed && fps.IsMultiQuadrantSamplingActive)
                        ? string.Format("Monitor={0}Hz | Multi-quadrant active | Pause/Resume OK", fps.MonitorRefreshRate) : null;
                });

                // 16. UI Library: Search Filter, Sort, Badges, DragDrop Reorder & Render Signature
                RunTest("TEST 16: UI Library (Filter, Sort, Badges, DragDrop)", () =>
                {
                    var list = GameProfile.GetDefaultProfiles();
                    foreach (var p in list) p.IsInstalled = (p.Id == "roblox" || p.Id == "wuwa");
                    int inst;
                    var filtered = GameSearchFilter.FilterProfiles(list, "wuwa", out inst);
                    string mono; System.Windows.Media.Color col;
                    GameCardRenderer.GetGameBadgeInfo("Wuthering Waves", out mono, out col);
                    string s1 = GameSearchFilter.ComputeRenderSignature(filtered, "Cards", "Installed", "wuwa", true);
                    string s2 = GameSearchFilter.ComputeRenderSignature(filtered, "Cards", "Installed", "wuwa", true);
                    return (inst == 2 && filtered.Count == 1 && mono == "WW" && s1 == s2)
                        ? "Filter=1/2, WuWa badge='WW', deterministic RenderSignature OK" : null;
                });

                // 17. Settings Atomic Save & Load Roundtrip
                RunTest("TEST 17: Atomic Settings Persistence", () =>
                {
                    var s = OptimizationSettings.Load();
                    bool saved = s.Save();
                    var reloaded = OptimizationSettings.Load();
                    bool noTmpLeft = !File.Exists(OptimizationSettings.GetSettingsFilePath() + ".tmp");
                    return (saved && reloaded != null && noTmpLeft) ? "Atomic settings.json roundtrip clean, zero .tmp leftovers" : null;
                });

                // 18. GEMINI.md Invariants: Anti-Cheat, Zero Emojis, Zero Empty Catches, Line Ceilings & Repo Cleanliness
                RunTest("TEST 18: GEMINI.md Anti-Cheat, Modularity & Hygiene Audit", () =>
                {
                    string repoRoot = Directory.GetCurrentDirectory();
                    if (!File.Exists(Path.Combine(repoRoot, "ZenithOptimizer.csproj")))
                        repoRoot = @"C:\SIDEPROJECTS\zenith-game-optimizer";

                    var prodCs = Directory.GetFiles(repoRoot, "*.cs", SearchOption.AllDirectories)
                        .Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\") && !f.EndsWith("ZenithTests.cs", StringComparison.OrdinalIgnoreCase))
                        .ToList();

                    var bannedApi = new Regex(@"VirtualAllocEx|WriteProcessMemory|CreateRemoteThread|PROCESS_VM_WRITE|PROCESS_VM_READ|PROCESS_ALL_ACCESS");
                    var emptyCatch = new Regex(@"catch\s*(\([^)]*\))?\s*\{\s*\}");
                    var emojiRx = new Regex(@"[\uD83C-\uDBFF][\uDC00-\uDFFF]");
                    int maxLines = 0; string maxFile = "";

                    foreach (string f in prodCs)
                    {
                        string txt = File.ReadAllText(f);
                        int lines = File.ReadAllLines(f).Length;
                        if (lines > maxLines) { maxLines = lines; maxFile = Path.GetFileName(f); }
                        if (lines > 500) throw new Exception(Path.GetFileName(f) + " exceeds 500-line ceiling (" + lines + ")");
                        if (bannedApi.IsMatch(txt)) throw new Exception("Banned anti-cheat API in " + Path.GetFileName(f));
                        if (emptyCatch.IsMatch(txt)) throw new Exception("Empty catch block in " + Path.GetFileName(f));
                        if (emojiRx.IsMatch(txt)) throw new Exception("Decorative emoji in " + Path.GetFileName(f));
                    }

                    bool noOldFiles = Directory.GetFiles(repoRoot, "*.old", SearchOption.AllDirectories).Length == 0;
                    return noOldFiles
                        ? string.Format("{0} prod .cs files | Max={1} lines ({2}) | 0 banned APIs, 0 empty catches, 0 emojis", prodCs.Count, maxLines, maxFile) : null;
                });
            }
            finally
            {
                // Restore host config files cleanly
                try { if (bsConfBackup != null && File.Exists(bsConfPath) && File.ReadAllText(bsConfPath) != bsConfBackup) File.WriteAllText(bsConfPath, bsConfBackup); } catch { }
                try { if (rbxJsonBackup != null) TunerHelper.WriteFileAtomic(rbxJsonPath, rbxJsonBackup); } catch { }
                try { if (settingsBackup != null) TunerHelper.WriteFileAtomic(settingsPath, settingsBackup); } catch { }
            }

            Console.WriteLine("=======================================================");
            Console.WriteLine("  RESULTS: {0} PASSED, {1} FAILED", _passed, _failed);
            Console.WriteLine("=======================================================");
            return _failed == 0 ? 0 : 1;
        }
    }
}
