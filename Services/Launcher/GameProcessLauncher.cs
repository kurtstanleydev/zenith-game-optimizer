using System;
using System.Diagnostics;
using System.IO;
using ZenithOptimizer.Models;

namespace ZenithOptimizer.Services.Launcher
{
    public static class GameProcessLauncher
    {
        private static void StartAndDispose(ProcessStartInfo psi)
        {
            using (Process p = Process.Start(psi))
            {
                // Intentionally release wrapper handle immediately after spawn
            }
        }

        private static bool TryStartFile(string filePath, string arguments)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = filePath,
                WorkingDirectory = Path.GetDirectoryName(filePath),
                UseShellExecute = true
            };
            if (!string.IsNullOrEmpty(arguments)) psi.Arguments = arguments;
            StartAndDispose(psi);
            return true;
        }

        private static void StartProtocol(string uri)
        {
            ProcessStartInfo psi = new ProcessStartInfo(uri) { UseShellExecute = true };
            StartAndDispose(psi);
        }

        public static bool LaunchGameProcess(GameProfile profile, string detectedPath, out string statusMessage)
        {
            statusMessage = "";
            if (profile == null)
            {
                statusMessage = "Profile is null.";
                return false;
            }

            string id = (profile.Id ?? "").ToLowerInvariant();
            try
            {
                if (!string.IsNullOrEmpty(detectedPath) && detectedPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && File.Exists(detectedPath))
                {
                    TryStartFile(detectedPath, null);
                    statusMessage = string.Format("Launched {0} with 0.500ms low-latency timer pre-armed.", profile.Name);
                    return true;
                }

                if (id.Contains("bluestacks"))
                {
                    string mlbbShortcut = StandaloneGameDetector.FindShortcut("Mobile Legends Bang Bang", "Mobile Legends");
                    if (TryStartFile(mlbbShortcut, null))
                    {
                        statusMessage = "Launched Mobile Legends (BlueStacks) with 0.500ms microsecond timer pre-armed.";
                        return true;
                    }

                    string exePath = detectedPath;
                    if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath) || exePath.EndsWith(".conf", StringComparison.OrdinalIgnoreCase))
                    {
                        string bsDetected;
                        BlueStacksDetector.DetectBlueStacks(out bsDetected);
                        exePath = (!string.IsNullOrEmpty(bsDetected) && bsDetected.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            ? bsDetected
                            : @"C:\Program Files\BlueStacks_nxt\HD-Player.exe";
                    }

                    if (TryStartFile(exePath, "--instance Pie64 --cmd launchApp --package \"com.mobile.legends\" --source desktop_shortcut"))
                    {
                        statusMessage = "Launched BlueStacks 5 and Mobile Legends with 0.500ms microsecond timer pre-armed.";
                        return true;
                    }
                    statusMessage = "BlueStacks executable not found.";
                    return false;
                }

                if (id.Equals("bloodborne", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryStartFile(StandaloneGameDetector.FindShortcut("Play Bloodborne", "Bloodborne"), null) ||
                        TryStartFile(detectedPath, null) ||
                        TryStartFile(@"C:\Games\Bloodborne\bbport-windows\Play Bloodborne.exe", null) ||
                        TryStartFile(@"C:\Games\Bloodborne\bbport-windows\Bloodborne.exe", null))
                    {
                        statusMessage = "Launched Bloodborne with 0.500ms low-latency timer pre-armed.";
                        return true;
                    }
                }

                if (id.Equals("acu", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryStartFile(StandaloneGameDetector.FindShortcut("Assassin's Creed Unity", "ACU", "AC Unity"), null) ||
                        TryStartFile(detectedPath, null) ||
                        TryStartFile(@"C:\Games\Assassin's Creed - Unity\ACU.exe", null))
                    {
                        statusMessage = "Launched Assassin's Creed Unity with 0.500ms timer pre-armed.";
                        return true;
                    }
                }

                if (id.Equals("ac4bf", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryStartFile(StandaloneGameDetector.FindShortcut("Assassin's Creed IV", "Black Flag", "AC4BF"), null) ||
                        TryStartFile(detectedPath, null) ||
                        TryStartFile(@"C:\Games\Assassins's Creed 4 - Black Flag\AC4BFSP.exe", null))
                    {
                        statusMessage = "Launched Assassin's Creed IV: Black Flag with 0.500ms timer pre-armed.";
                        return true;
                    }
                }

                if (id.Equals("magicchess", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryStartFile(StandaloneGameDetector.FindShortcut("Magic Chess", "moontonmcgglauncher", "MagicChessGoGo"), null) ||
                        TryStartFile(detectedPath, null) ||
                        TryStartFile(@"C:\Program Files (x86)\MagicChessGoGo\MagicChessGoGo\MagicChessGoGo.exe", null) ||
                        TryStartFile(@"C:\Program Files (x86)\MagicChessGoGo\moontonmcgglauncher.exe", null))
                    {
                        statusMessage = "Launched Magic Chess: Go Go with 0.500ms timer pre-armed.";
                        return true;
                    }
                }

                if (id.Equals("valo", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryStartFile(StandaloneGameDetector.FindShortcut("VALORANT"), null))
                    {
                        statusMessage = "Launched Valorant with 0.500ms microsecond timer pre-armed.";
                        return true;
                    }
                    string riotClient = RiotGameDetector.FindRiotClientExe();
                    if (TryStartFile(riotClient, "--launch-product=valorant --launch-patchline=live") ||
                        TryStartFile(detectedPath, null))
                    {
                        statusMessage = "Launched Valorant via Riot Client with 0.500ms microsecond timer pre-armed.";
                        return true;
                    }
                    statusMessage = "Valorant launcher could not be found.";
                    return false;
                }

                if (id.Equals("lol", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryStartFile(StandaloneGameDetector.FindShortcut("League of Legends"), null))
                    {
                        statusMessage = "Launched League of Legends with low-latency priority pre-armed.";
                        return true;
                    }
                    string riotClient = RiotGameDetector.FindRiotClientExe();
                    if (TryStartFile(riotClient, "--launch-product=league_of_legends --launch-patchline=live") ||
                        TryStartFile(detectedPath, null))
                    {
                        statusMessage = "Launched League of Legends with low-latency priority pre-armed.";
                        return true;
                    }
                    statusMessage = "League of Legends launcher could not be found.";
                    return false;
                }

                if (id.Equals("roblox", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryStartFile(StandaloneGameDetector.FindShortcut("Roblox Player", "Roblox"), null))
                    {
                        statusMessage = "Launched Roblox Player with 0.500ms microsecond timer pre-armed.";
                        return true;
                    }
                    if (!string.IsNullOrEmpty(detectedPath) && detectedPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && TryStartFile(detectedPath, "--app"))
                    {
                        statusMessage = "Launched Roblox Player with 0.500ms microsecond timer pre-armed.";
                        return true;
                    }
                    StartProtocol("roblox-player:1");
                    statusMessage = "Launched Roblox Player protocol with 0.500ms microsecond timer pre-armed.";
                    return true;
                }

                if (id.Equals("tekken7", StringComparison.OrdinalIgnoreCase) || id.Equals("tekken8", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryStartFile(StandaloneGameDetector.FindShortcut("TEKKEN 7", "Tekken 7", "TEKKEN 8", "Tekken 8", "Tekken"), null) ||
                        (!string.IsNullOrEmpty(detectedPath) && detectedPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && TryStartFile(detectedPath, null)))
                    {
                        statusMessage = string.Format("Launched {0} with 0.500ms microsecond timer pre-armed.", profile.Name);
                        return true;
                    }
                    int sId = id.Equals("tekken8", StringComparison.OrdinalIgnoreCase) ? 1778820 : 389730;
                    StartProtocol("steam://rungameid/" + sId.ToString());
                    statusMessage = string.Format("Launched {0} via Steam with 0.500ms microsecond timer pre-armed.", profile.Name);
                    return true;
                }

                int steamId = 0;
                if (id.Equals("cs2", StringComparison.OrdinalIgnoreCase)) steamId = 730;
                else if (id.Equals("apex", StringComparison.OrdinalIgnoreCase)) steamId = 1172470;
                else if (id.Equals("dota2", StringComparison.OrdinalIgnoreCase)) steamId = 570;

                if (steamId > 0)
                {
                    StartProtocol("steam://rungameid/" + steamId.ToString());
                    statusMessage = string.Format("Launched {0} via Steam with 0.500ms microsecond timer pre-armed.", profile.Name);
                    return true;
                }

                if (id.Equals("fortnite", StringComparison.OrdinalIgnoreCase))
                {
                    StartProtocol("com.epicgames.launcher://apps/Fortnite?action=launch&silent=true");
                    statusMessage = "Launched Fortnite via Epic Games with pre-armed timer.";
                    return true;
                }

                if (id.Equals("genshin", StringComparison.OrdinalIgnoreCase))
                {
                    if (TryStartFile(detectedPath, null))
                    {
                        statusMessage = "Launched Genshin Impact / Star Rail with pre-armed timer.";
                        return true;
                    }
                    statusMessage = "Genshin Impact executable not found.";
                    return false;
                }

                if (id.Equals("minecraft", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(detectedPath) && detectedPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && TryStartFile(detectedPath, null))
                    {
                        statusMessage = "Launched Minecraft with pre-armed timer.";
                        return true;
                    }
                    StartProtocol("minecraft:");
                    statusMessage = "Launched Minecraft with pre-armed timer.";
                    return true;
                }

                if (TryStartFile(detectedPath, null))
                {
                    statusMessage = string.Format("Launched {0} with pre-armed profile.", profile.Name);
                    return true;
                }

                statusMessage = string.Format("Pre-armed {0}. Launch the game manually to engage active tracking.", profile.Name);
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[GameProcessLauncher] Launch error: " + ex.Message);
                statusMessage = string.Format("Failed to launch {0}: {1}", profile.Name, ex.Message);
                return false;
            }
        }
    }
}
