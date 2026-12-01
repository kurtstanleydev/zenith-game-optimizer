using System;
using System.IO;
using System.Text.RegularExpressions;

namespace ZenithOptimizer.Services.Launcher
{
    public static class RiotGameDetector
    {
        private static readonly Regex RiotClientJsonRegex = new Regex(@"""([^""]*RiotClientServices\.exe)""", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex ProductInstallPathRegex = new Regex(@"product_install_full_path:\s*""?([^""\r\n]+)""?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        private static readonly string[] ValorantDirectCandidates = new string[]
        {
            @"C:\Riot Games\VALORANT\live\VALORANT.exe",
            @"D:\Riot Games\VALORANT\live\VALORANT.exe",
            @"E:\Riot Games\VALORANT\live\VALORANT.exe"
        };

        private static readonly string[] LeagueDirectCandidates = new string[]
        {
            @"C:\Riot Games\League of Legends\LeagueClient.exe",
            @"D:\Riot Games\League of Legends\LeagueClient.exe",
            @"E:\Riot Games\League of Legends\LeagueClient.exe"
        };

        private static readonly object _riotCacheLock = new object();
        private static string _cachedRiotClientExe;
        private static bool _hasCachedRiotClient;
        private static DateTime _riotCacheUtc = DateTime.MinValue;
        private const double RiotCacheTtlSeconds = 30.0;

        public static void InvalidateCache()
        {
            lock (_riotCacheLock)
            {
                _cachedRiotClientExe = null;
                _hasCachedRiotClient = false;
                _riotCacheUtc = DateTime.MinValue;
            }
        }

        public static void WarmCache()
        {
            FindRiotClientExe();
        }

        public static string FindRiotClientExe()
        {
            lock (_riotCacheLock)
            {
                if (_hasCachedRiotClient && (DateTime.UtcNow - _riotCacheUtc).TotalSeconds < RiotCacheTtlSeconds)
                {
                    return _cachedRiotClientExe;
                }

                string found = null;
                string defaultClient = @"C:\Riot Games\Riot Client\RiotClientServices.exe";
                if (File.Exists(defaultClient))
                {
                    found = defaultClient;
                }
                else
                {
                    string jsonPath = @"C:\ProgramData\Riot Games\RiotClientInstalls.json";
                    if (File.Exists(jsonPath))
                    {
                        try
                        {
                            string content = File.ReadAllText(jsonPath);
                            foreach (Match m in RiotClientJsonRegex.Matches(content))
                            {
                                string candidate = m.Groups[1].Value.Replace(@"\\", @"\").Replace('/', '\\');
                                if (File.Exists(candidate))
                                {
                                    found = candidate;
                                    break;
                                }
                            }
                        }
                        catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
                    }
                }

                _cachedRiotClientExe = found;
                _hasCachedRiotClient = true;
                _riotCacheUtc = DateTime.UtcNow;
                return found;
            }
        }

        private static string FindProductInstallDir(string productFolderName)
        {
            string metaPath = Path.Combine(@"C:\ProgramData\Riot Games\Metadata", productFolderName, productFolderName + ".product_settings.yaml");
            if (File.Exists(metaPath))
            {
                try
                {
                    string yaml = File.ReadAllText(metaPath);
                    Match m = ProductInstallPathRegex.Match(yaml);
                    if (m.Success)
                    {
                        string dir = m.Groups[1].Value.Trim().Replace('/', '\\');
                        if (Directory.Exists(dir)) return dir;
                    }
                }
                catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
            }
            return null;
        }

        public static bool DetectValorant(out string detectedPath)
        {
            detectedPath = null;
            string sc = StandaloneGameDetector.FindShortcut("VALORANT");
            if (!string.IsNullOrEmpty(sc))
            {
                detectedPath = sc;
                return true;
            }

            string riotClient = FindRiotClientExe();
            string metaDir = FindProductInstallDir("valorant.live");
            if (!string.IsNullOrEmpty(metaDir))
            {
                string valoExe = Path.Combine(metaDir, "VALORANT.exe");
                detectedPath = File.Exists(valoExe) ? valoExe : (!string.IsNullOrEmpty(riotClient) ? riotClient : metaDir);
                return true;
            }

            for (int i = 0; i < ValorantDirectCandidates.Length; i++)
            {
                if (File.Exists(ValorantDirectCandidates[i]))
                {
                    detectedPath = ValorantDirectCandidates[i];
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(riotClient) && Directory.Exists(@"C:\Riot Games\VALORANT"))
            {
                detectedPath = riotClient;
                return true;
            }

            return false;
        }

        public static bool DetectLeague(out string detectedPath)
        {
            detectedPath = null;
            string sc = StandaloneGameDetector.FindShortcut("League of Legends");
            if (!string.IsNullOrEmpty(sc))
            {
                detectedPath = sc;
                return true;
            }

            string riotClient = FindRiotClientExe();
            string metaDir = FindProductInstallDir("league_of_legends.live");
            if (!string.IsNullOrEmpty(metaDir))
            {
                string leagueClient = Path.Combine(metaDir, "LeagueClient.exe");
                detectedPath = File.Exists(leagueClient) ? leagueClient : (!string.IsNullOrEmpty(riotClient) ? riotClient : metaDir);
                return true;
            }

            for (int i = 0; i < LeagueDirectCandidates.Length; i++)
            {
                if (File.Exists(LeagueDirectCandidates[i]))
                {
                    detectedPath = LeagueDirectCandidates[i];
                    return true;
                }
            }

            return false;
        }
    }
}
