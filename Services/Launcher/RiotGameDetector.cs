using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;

namespace ZenithOptimizer.Services.Launcher
{
    public static class RiotGameDetector
    {
        private static readonly Regex RiotClientJsonRegex = new Regex(@"""([^""]*RiotClientServices\.exe)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex ProductInstallPathRegex = new Regex(@"product_install_full_path:\s*""?([^""\r\n]+)""?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly string[] ValorantCandidates = { @"C:\Riot Games\VALORANT\live\VALORANT.exe", @"D:\Riot Games\VALORANT\live\VALORANT.exe", @"E:\Riot Games\VALORANT\live\VALORANT.exe" };
        private static readonly string[] LeagueCandidates = { @"C:\Riot Games\League of Legends\LeagueClient.exe", @"D:\Riot Games\League of Legends\LeagueClient.exe", @"E:\Riot Games\League of Legends\LeagueClient.exe" };

        private static readonly object _riotCacheLock = new object();
        private static string _cachedRiotClientExe;
        private static bool _hasCachedRiotClient;
        private static DateTime _riotCacheUtc = DateTime.MinValue;

        public static void InvalidateCache() { lock (_riotCacheLock) { _cachedRiotClientExe = null; _hasCachedRiotClient = false; _riotCacheUtc = DateTime.MinValue; } }
        public static void WarmCache() { FindRiotClientExe(); }

        public static string FindRiotClientExe()
        {
            lock (_riotCacheLock)
            {
                if (_hasCachedRiotClient && (DateTime.UtcNow - _riotCacheUtc).TotalSeconds < 30.0) return _cachedRiotClientExe;
                string found = null;
                const string defClient = @"C:\Riot Games\Riot Client\RiotClientServices.exe";
                if (File.Exists(defClient)) found = defClient;
                else if (File.Exists(@"C:\ProgramData\Riot Games\RiotClientInstalls.json"))
                {
                    try
                    {
                        foreach (Match m in RiotClientJsonRegex.Matches(File.ReadAllText(@"C:\ProgramData\Riot Games\RiotClientInstalls.json")))
                        {
                            string cand = m.Groups[1].Value.Replace(@"\\", @"\").Replace('/', '\\');
                            if (File.Exists(cand)) { found = cand; break; }
                        }
                    }
                    catch (Exception ex) { Debug.WriteLine(ex.Message); }
                }
                _cachedRiotClientExe = found; _hasCachedRiotClient = true; _riotCacheUtc = DateTime.UtcNow;
                return found;
            }
        }

        private static string FindProductInstallDir(string folder)
        {
            string meta = Path.Combine(@"C:\ProgramData\Riot Games\Metadata", folder, folder + ".product_settings.yaml");
            if (!File.Exists(meta)) return null;
            try
            {
                Match m = ProductInstallPathRegex.Match(File.ReadAllText(meta));
                if (m.Success) { string dir = m.Groups[1].Value.Trim().Replace('/', '\\'); if (Directory.Exists(dir)) return dir; }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return null;
        }

        private static bool DetectRiotTitle(string shortcutName, string metaFolder, string exeName, string[] candidates, string fallbackDir, out string detectedPath)
        {
            detectedPath = StandaloneGameDetector.FindShortcut(shortcutName);
            if (!string.IsNullOrEmpty(detectedPath)) return true;

            string client = FindRiotClientExe(), metaDir = FindProductInstallDir(metaFolder);
            if (!string.IsNullOrEmpty(metaDir))
            {
                string exe = Path.Combine(metaDir, exeName);
                detectedPath = File.Exists(exe) ? exe : (!string.IsNullOrEmpty(client) ? client : metaDir);
                return true;
            }
            foreach (string c in candidates) if (File.Exists(c)) { detectedPath = c; return true; }
            if (fallbackDir != null && !string.IsNullOrEmpty(client) && Directory.Exists(fallbackDir)) { detectedPath = client; return true; }
            return false;
        }

        public static bool DetectValorant(out string detectedPath) { return DetectRiotTitle("VALORANT", "valorant.live", "VALORANT.exe", ValorantCandidates, @"C:\Riot Games\VALORANT", out detectedPath); }
        public static bool DetectLeague(out string detectedPath) { return DetectRiotTitle("League of Legends", "league_of_legends.live", "LeagueClient.exe", LeagueCandidates, null, out detectedPath); }
    }
}
