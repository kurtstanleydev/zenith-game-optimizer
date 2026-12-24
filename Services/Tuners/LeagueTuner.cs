using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace ZenithOptimizer.Services.Tuners
{
    public class LeagueTuner : IGameTuner
    {
        private static string _cachedConfigPath;

        public string GameId { get { return "league"; } }
        public string GameName { get { return "League of Legends"; } }

        public bool Apply(out string message) { return OptimizeLeagueGameConfig(out message); }
        public bool Restore(out string message) { return RestoreLeagueGameConfig(out message); }
        public string GetStatus() { return GetLeagueStatus(); }

        public string GetLeagueConfigPath()
        {
            if (!string.IsNullOrEmpty(_cachedConfigPath) && File.Exists(_cachedConfigPath)) return _cachedConfigPath;
            string[] candidates = new[]
            {
                @"C:\Riot Games\League of Legends\Config\game.cfg",
                @"D:\Riot Games\League of Legends\Config\game.cfg",
                @"E:\Riot Games\League of Legends\Config\game.cfg"
            };
            foreach (string path in candidates)
                if (File.Exists(path)) { _cachedConfigPath = path; return path; }

            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Riot Games, Inc\League of Legends"))
                {
                    object val = key != null ? key.GetValue("Location") : null;
                    if (val != null)
                    {
                        string p = Path.Combine(val.ToString(), @"Config\game.cfg");
                        if (File.Exists(p)) { _cachedConfigPath = p; return p; }
                    }
                }
            }
            catch (Exception exDiag) { Debug.WriteLine("[LeagueTuner] Registry: " + exDiag.Message); }
            return candidates[0];
        }

        public string GetLeagueStatus()
        {
            string path = GetLeagueConfigPath();
            if (File.Exists(path))
            {
                try
                {
                    if (File.ReadAllText(path).IndexOf("WaitForVerticalSync=0", StringComparison.OrdinalIgnoreCase) >= 0)
                        return "Optimized (VSync Off • Low Latency)";
                }
                catch (Exception exDiag) { Debug.WriteLine("[LeagueTuner] Status: " + exDiag.Message); }
            }
            return "Standard Configuration";
        }

        public bool OptimizeLeagueGameConfig(out string message)
        {
            if (TunerHelper.IsProcessRunning("League of Legends"))
            {
                message = "Close active League of Legends match before modifying game.cfg.";
                return true;
            }
            string path = GetLeagueConfigPath();
            if (!File.Exists(path)) { message = "League of Legends game.cfg not found."; return false; }
            try
            {
                TunerHelper.BackupConfig(path);
                string text = File.ReadAllText(path);
                text = TunerHelper.ReplaceOrInsert(text, "Performance", "CharacterInking", "0");
                text = TunerHelper.ReplaceOrInsert(text, "Performance", "EnableHUDAnimations", "0");
                text = TunerHelper.ReplaceOrInsert(text, "General", "WaitForVerticalSync", "0");
                TunerHelper.WriteFileAtomic(path, text);
                message = "game.cfg optimized: VSync off, HUD animations & character inking disabled (zero visual quality loss).";
                return true;
            }
            catch (Exception ex) { message = "Failed to optimize game.cfg: " + ex.Message; return false; }
        }

        public bool RestoreLeagueGameConfig(out string message)
        {
            return TunerHelper.RestoreBackup(GetLeagueConfigPath(), "League of Legends game.cfg restored from backup.", out message);
        }
    }
}
