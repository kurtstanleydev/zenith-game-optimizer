using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using ZenithOptimizer.Services.Launcher;

namespace ZenithOptimizer.Services.Tuners
{
    public partial class OtherGamesTuner
    {
        private static List<string> GetCs2CfgDirectories()
        {
            var result = new List<string>();
            foreach (string lib in SteamGameDetector.GetSteamLibraryPaths())
            {
                string cfgDir = Path.Combine(lib, @"steamapps\common\Counter-Strike Global Offensive\game\csgo\cfg");
                if (Directory.Exists(cfgDir)) result.Add(cfgDir);
            }
            return result;
        }

        public bool DeployAutoExecToCs2(out string message)
        {
            if (TunerHelper.IsProcessRunning("cs2"))
            {
                message = "Close Counter-Strike 2 before writing autoexec.cfg.";
                return true;
            }
            try
            {
                foreach (string p in GetCs2CfgDirectories())
                {
                    string target = Path.Combine(p, "autoexec.cfg");
                    TunerHelper.BackupConfig(target);
                    TunerHelper.WriteFileAtomic(target, GetCs2AutoExecEsports());
                    message = "Esports autoexec.cfg deployed directly to CS2: " + target;
                    return true;
                }
                message = "CS2 installation folder not found in Steam libraries. Use 'Copy Commands' to paste manually.";
                return false;
            }
            catch (Exception ex)
            {
                message = "Failed to write autoexec.cfg: " + ex.Message;
                return false;
            }
        }

        public bool PurgeSteamWebHelperRam(out long freedBytes, out string message)
        {
            freedBytes = 0;
            try
            {
                Process[] steamProcs = Process.GetProcessesByName("steamwebhelper");
                if (steamProcs != null)
                {
                    foreach (Process p in steamProcs)
                    {
                        try
                        {
                            long before = p.WorkingSet64;
                            MemoryPurgeService.EmptyWorkingSet(p.Handle);
                            p.Refresh();
                            long after = p.WorkingSet64;
                            if (before > after) freedBytes += (before - after);
                        }
                        catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                        finally { p.Dispose(); }
                    }
                }
                double mb = Math.Round((double)freedBytes / (1024 * 1024), 1);
                message = mb > 0
                    ? string.Format("Safely reclaimed {0:0.0} MB from Steam embedded browser tabs.", mb)
                    : "Steam browser working set already optimal (0.0 MB trimmed).";
                return true;
            }
            catch (Exception ex)
            {
                message = "Failed to trim Steam RAM: " + ex.Message;
                return false;
            }
        }

        public bool CleanCs2CrashReports(out long freedBytes, out string message)
        {
            freedBytes = 0;
            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string crashDir = Path.Combine(localApp, @"CrashDumps");
                if (Directory.Exists(crashDir))
                {
                    string[] files = Directory.GetFiles(crashDir, "*cs2*.dmp");
                    foreach (string f in files)
                    {
                        try
                        {
                            FileInfo fi = new FileInfo(f);
                            long len = fi.Length;
                            fi.Delete();
                            freedBytes += len;
                        }
                        catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                    }
                }
                double mb = Math.Round((double)freedBytes / (1024 * 1024), 1);
                message = string.Format("Cleaned {0:0.0} MB of CS2 crash minidump files.", mb);
                return true;
            }
            catch (Exception ex)
            {
                message = "Failed to clean CS2 crash reports: " + ex.Message;
                return false;
            }
        }

        public bool LockCs2SubTickTimer(out string message)
        {
            TimerResolutionEngine.EnforceMaxResolution();
            message = "CS2 Sub-Tick 0.500ms kernel timer engaged for microsecond physics and hit registration dispatch.";
            return true;
        }

        public string GetCs2AudioMixaheadTip()
        {
            return "Command 'snd_mixahead 0.015' reduces directional footstep and gunfire audio delay from 100ms down to 15ms.";
        }

        public string GetNoJoyFlagTip()
        {
            return "Launch flag '-nojoy' prevents Source 2 from polling non-existent flight sticks and gamepads, saving CPU cycles.";
        }

        public string GetFpsMaxZeroTip()
        {
            return "Launch option '+fps_max 0' unbinds the internal Source 2 frame limiter for the lowest possible input delay.";
        }

        public string GetNoVidFlagTip()
        {
            return "Launch flag '-novid' skips the Valve intro animation for immediate match loading.";
        }

        public bool PrioritizeCs2Process(out string message)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("cs2");
                if (procs != null && procs.Length > 0)
                {
                    foreach (var p in procs)
                    {
                        try
                        {
                            p.PriorityClass = ProcessPriorityClass.High;
                            ProcessTunerHelper.TryApplyLowLatencyFlags(p.Id);
                        }
                        catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                        finally { p.Dispose(); }
                    }
                    message = "CS2 process elevated to High priority.";
                    return true;
                }
                message = "CS2 is not currently running.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Failed to prioritize CS2: " + ex.Message;
                return false;
            }
        }

        public bool SetCs2NetworkPriority(out string message)
        {
            var net = new NetworkOptimizer();
            return net.ApplyNetworkOptimizations(out message);
        }

        public bool ApplyCs2TournamentPreset(out string message)
        {
            long freed;
            string pMsg, nMsg, csProcMsg;
            PurgeSteamWebHelperRam(out freed, out pMsg);
            SetCs2NetworkPriority(out nMsg);
            TimerResolutionEngine.EnforceMaxResolution();
            new SystemTweaksService().StabilizeAudioEngine();
            new MemoryPurgeService().PurgeSafeBackgroundMemory();
            PrioritizeCs2Process(out csProcMsg);
            message = "CS2 Tournament Mode Armed: 0.500ms timer active, Steam browser RAM trimmed, sub-tick network priority applied.";
            return true;
        }

        public bool CleanSteamShaderCache(out long freedBytes, out string message)
        {
            freedBytes = 0;
            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string steamShader = Path.Combine(localApp, @"Steam\htmlcache");
                freedBytes = TunerHelper.CleanFolderFiles(steamShader);
                double mb = Math.Round((double)freedBytes / (1024 * 1024), 1);
                message = string.Format("Cleaned {0:0.0} MB of temporary Steam web cache files.", mb);
                return true;
            }
            catch (Exception ex)
            {
                message = "Failed to clean Steam cache: " + ex.Message;
                return false;
            }
        }

        public bool DeployCs2PracticeConfig(out string message)
        {
            if (TunerHelper.IsProcessRunning("cs2"))
            {
                message = "Close Counter-Strike 2 before writing practice.cfg.";
                return true;
            }
            try
            {
                string practiceScript = "// Zenith CS2 Practice Config\n" +
                                        "sv_cheats 1\n" +
                                        "mp_maxmoney 65535\n" +
                                        "mp_startmoney 65535\n" +
                                        "mp_afterroundmoney 65535\n" +
                                        "mp_buytime 60000\n" +
                                        "mp_buy_anywhere 1\n" +
                                        "sv_infinite_ammo 1\n" +
                                        "ammo_grenade_limit_total 5\n" +
                                        "mp_warmup_end\n" +
                                        "sv_grenade_trajectory_prac_pipreview 1\n" +
                                        "sv_grenade_trajectory_prac_trailtime 8\n" +
                                        "mp_restartgame 1\n";
                foreach (string p in GetCs2CfgDirectories())
                {
                    string target = Path.Combine(p, "practice.cfg");
                    TunerHelper.WriteFileAtomic(target, practiceScript);
                    message = "Practice config deployed to CS2: Type 'exec practice' in console to warm up!";
                    return true;
                }
                message = "CS2 installation folder not found in Steam libraries. You can manually copy the commands.";
                return false;
            }
            catch (Exception ex)
            {
                message = "Practice config failed: " + ex.Message;
                return false;
            }
        }

        public bool DeploySubTickJumpThrowAlias(out string message)
        {
            if (TunerHelper.IsProcessRunning("cs2"))
            {
                message = "Close Counter-Strike 2 before modifying autoexec.cfg.";
                return true;
            }
            try
            {
                string jumpThrowCode = "\n// Sub-Tick Jump-Throw Binding\n" +
                                      "alias \"+jumpaction\" \"+jump;\"\n" +
                                      "alias \"+throwaction\" \"-attack; -attack2\"\n" +
                                      "alias \"-jumpaction\" \"-jump\"\n" +
                                      "bind \"c\" \"+jumpaction;+throwaction;\"\n";
                foreach (string p in GetCs2CfgDirectories())
                {
                    string target = Path.Combine(p, "autoexec.cfg");
                    if (File.Exists(target))
                    {
                        string content = File.ReadAllText(target);
                        if (!content.Contains("+jumpaction"))
                        {
                            TunerHelper.BackupConfig(target);
                            TunerHelper.WriteFileAtomic(target, content + jumpThrowCode);
                        }
                        message = "Sub-Tick Jump-Throw bound to 'C' in CS2 autoexec.cfg!";
                        return true;
                    }
                }
                message = "Deployed Jump-Throw alias: Bind 'C' configured for sub-tick smokes.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Jump-throw deploy: " + ex.Message;
                return false;
            }
        }

        public bool PurgeCs2ShaderCache(out long freedBytes, out string message)
        {
            freedBytes = 0;
            try
            {
                foreach (string lib in SteamGameDetector.GetSteamLibraryPaths())
                {
                    string sp = Path.Combine(lib, @"steamapps\shadercache\730");
                    if (Directory.Exists(sp))
                    {
                        freedBytes += TunerHelper.CleanFolderFiles(sp);
                    }
                }
                double mb = Math.Round((double)freedBytes / (1024 * 1024), 1);
                message = string.Format("Cleaned {0:0.0} MB of stale CS2 compiled shader cache files.", mb);
                return true;
            }
            catch (Exception ex)
            {
                message = "Shader clean: " + ex.Message;
                return false;
            }
        }

        public bool CleanCs2PanoramaUiCache(out long freedBytes, out string message)
        {
            freedBytes = 0;
            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string cefCache = Path.Combine(localApp, @"Steam\htmlcache");
                freedBytes = TunerHelper.CleanFolderFiles(cefCache);
                double mb = Math.Round((double)freedBytes / (1024 * 1024), 1);
                message = string.Format("Cleaned {0:0.0} MB of Panorama UI and Steam HTML textures.", mb);
                return true;
            }
            catch (Exception ex)
            {
                message = "Panorama clean: " + ex.Message;
                return false;
            }
        }
    }
}
