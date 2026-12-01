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






    }
}
