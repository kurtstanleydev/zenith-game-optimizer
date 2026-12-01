using System;
using System.IO;
using System.Text.RegularExpressions;

namespace ZenithOptimizer.Services.Launcher
{
    public static class RiotGameDetector
    {
        public static string FindRiotClientExe()
        {
            string defaultClient = @"C:\Riot Games\Riot Client\RiotClientServices.exe";
            if (File.Exists(defaultClient)) return defaultClient;

            string jsonPath = @"C:\ProgramData\Riot Games\RiotClientInstalls.json";
            if (File.Exists(jsonPath))
            {
                try
                {
                    string content = File.ReadAllText(jsonPath);
                    foreach (Match m in Regex.Matches(content, @"""([^""]*RiotClientServices\.exe)""", RegexOptions.IgnoreCase))
                    {
                        string candidate = m.Groups[1].Value.Replace(@"\\", @"\").Replace('/', '\\');
                        if (File.Exists(candidate)) return candidate;
                    }
                }
                catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
            }
            return null;
        }

        private static string FindProductInstallDir(string productFolderName)
        {
            string metaPath = Path.Combine(@"C:\ProgramData\Riot Games\Metadata", productFolderName, productFolderName + ".product_settings.yaml");
            if (File.Exists(metaPath))
            {
                try
                {
                    string yaml = File.ReadAllText(metaPath);
                    Match m = Regex.Match(yaml, @"product_install_full_path:\s*""?([^""\r\n]+)""?", RegexOptions.IgnoreCase);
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

            string[] directCandidates = new[]
            {
                @"C:\Riot Games\VALORANT\live\VALORANT.exe",
                @"D:\Riot Games\VALORANT\live\VALORANT.exe",
                @"E:\Riot Games\VALORANT\live\VALORANT.exe"
            };
            foreach (string exe in directCandidates)
            {
                if (File.Exists(exe))
                {
                    detectedPath = exe;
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

            string[] directCandidates = new[]
            {
                @"C:\Riot Games\League of Legends\LeagueClient.exe",
                @"D:\Riot Games\League of Legends\LeagueClient.exe",
                @"E:\Riot Games\League of Legends\LeagueClient.exe"
            };
            foreach (string exe in directCandidates)
            {
                if (File.Exists(exe))
                {
                    detectedPath = exe;
                    return true;
                }
            }

            return false;
        }
    }
}
