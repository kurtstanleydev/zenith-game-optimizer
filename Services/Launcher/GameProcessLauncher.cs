using System;
using System.Diagnostics;
using System.IO;
using ZenithOptimizer.Models;

namespace ZenithOptimizer.Services.Launcher
{
    public static class GameProcessLauncher
    {
        private static void StartAndDispose(ProcessStartInfo psi) { using (Process.Start(psi)) { } }

        private static bool TryStartFile(string filePath, string arguments = null)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return false;
            var psi = new ProcessStartInfo { FileName = filePath, WorkingDirectory = Path.GetDirectoryName(filePath), UseShellExecute = true };
            if (!string.IsNullOrEmpty(arguments)) psi.Arguments = arguments;
            StartAndDispose(psi);
            return true;
        }

        private static bool StartProtocol(string uri, string msg, out string statusMessage)
        {
            StartAndDispose(new ProcessStartInfo(uri) { UseShellExecute = true });
            statusMessage = msg;
            return true;
        }

        private static bool TryAny(string msg, out string statusMessage, params string[] paths)
        {
            foreach (string p in paths) if (TryStartFile(p)) { statusMessage = msg; return true; }
            statusMessage = "";
            return false;
        }

        public static bool LaunchGameProcess(GameProfile profile, string detectedPath, out string statusMessage)
        {
            statusMessage = "";
            if (profile == null) { statusMessage = "Profile is null."; return false; }

            string id = (profile.Id ?? "").ToLowerInvariant();
            try
            {
                if (!string.IsNullOrEmpty(detectedPath) && detectedPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && TryStartFile(detectedPath))
                { statusMessage = string.Format("Launched {0} with 0.500ms timer pre-armed.", profile.Name); return true; }

                if (id.Contains("bluestacks"))
                {
                    if (TryStartFile(StandaloneGameDetector.FindShortcut("Mobile Legends Bang Bang", "Mobile Legends")))
                    { statusMessage = "Launched Mobile Legends (BlueStacks) with 0.500ms timer pre-armed."; return true; }
                    string exe = detectedPath;
                    if (string.IsNullOrEmpty(exe) || !File.Exists(exe) || exe.EndsWith(".conf", StringComparison.OrdinalIgnoreCase))
                    {
                        string bs; BlueStacksDetector.DetectBlueStacks(out bs);
                        exe = (!string.IsNullOrEmpty(bs) && bs.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) ? bs : @"C:\Program Files\BlueStacks_nxt\HD-Player.exe";
                    }
                    if (TryStartFile(exe, "--instance Pie64 --cmd launchApp --package \"com.mobile.legends\" --source desktop_shortcut"))
                    { statusMessage = "Launched BlueStacks 5 and Mobile Legends with 0.500ms timer pre-armed."; return true; }
                    statusMessage = "BlueStacks executable not found."; return false;
                }

                switch (id)
                {
                    case "bloodborne":
                        if (TryAny("Launched Bloodborne with 0.500ms timer pre-armed.", out statusMessage, StandaloneGameDetector.FindShortcut("Play Bloodborne", "Bloodborne"), detectedPath, @"C:\Games\Bloodborne\bbport-windows\Play Bloodborne.exe", @"C:\Games\Bloodborne\bbport-windows\Bloodborne.exe")) return true;
                        break;
                    case "acu":
                        if (TryAny("Launched Assassin's Creed Unity with 0.500ms timer pre-armed.", out statusMessage, StandaloneGameDetector.FindShortcut("Assassin's Creed Unity", "ACU", "AC Unity"), detectedPath, @"C:\Games\Assassin's Creed - Unity\ACU.exe")) return true;
                        break;
                    case "ac4bf":
                        if (TryAny("Launched Assassin's Creed IV: Black Flag with 0.500ms timer pre-armed.", out statusMessage, StandaloneGameDetector.FindShortcut("Assassin's Creed IV", "Black Flag", "AC4BF"), detectedPath, @"C:\Games\Assassins's Creed 4 - Black Flag\AC4BFSP.exe")) return true;
                        break;
                    case "magicchess":
                        if (TryAny("Launched Magic Chess: Go Go with 0.500ms timer pre-armed.", out statusMessage, StandaloneGameDetector.FindShortcut("Magic Chess", "moontonmcgglauncher", "MagicChessGoGo"), detectedPath, @"C:\Program Files (x86)\MagicChessGoGo\MagicChessGoGo\MagicChessGoGo.exe", @"C:\Program Files (x86)\MagicChessGoGo\moontonmcgglauncher.exe")) return true;
                        break;
                    case "valo":
                        if (TryStartFile(StandaloneGameDetector.FindShortcut("VALORANT")) || TryStartFile(RiotGameDetector.FindRiotClientExe(), "--launch-product=valorant --launch-patchline=live") || TryStartFile(detectedPath))
                        { statusMessage = "Launched Valorant with 0.500ms timer pre-armed."; return true; }
                        statusMessage = "Valorant launcher could not be found."; return false;
                    case "lol":
                        if (TryStartFile(StandaloneGameDetector.FindShortcut("League of Legends")) || TryStartFile(RiotGameDetector.FindRiotClientExe(), "--launch-product=league_of_legends --launch-patchline=live") || TryStartFile(detectedPath))
                        { statusMessage = "Launched League of Legends with low-latency priority pre-armed."; return true; }
                        statusMessage = "League of Legends launcher could not be found."; return false;
                    case "roblox":
                        if (TryStartFile(StandaloneGameDetector.FindShortcut("Roblox Player", "Roblox")) || (!string.IsNullOrEmpty(detectedPath) && detectedPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && TryStartFile(detectedPath, "--app")))
                        { statusMessage = "Launched Roblox Player with 0.500ms timer pre-armed."; return true; }
                        return StartProtocol("roblox-player:1", "Launched Roblox Player protocol with 0.500ms timer pre-armed.", out statusMessage);
                    case "tekken7":
                    case "tekken8":
                        if (TryStartFile(StandaloneGameDetector.FindShortcut("TEKKEN 7", "Tekken 7", "TEKKEN 8", "Tekken 8", "Tekken")) || (!string.IsNullOrEmpty(detectedPath) && detectedPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && TryStartFile(detectedPath)))
                        { statusMessage = string.Format("Launched {0} with 0.500ms timer pre-armed.", profile.Name); return true; }
                        return StartProtocol("steam://rungameid/" + (id == "tekken8" ? "1778820" : "389730"), string.Format("Launched {0} via Steam with 0.500ms timer pre-armed.", profile.Name), out statusMessage);
                    case "cs2": return StartProtocol("steam://rungameid/730", "Launched Counter-Strike 2 via Steam with 0.500ms timer pre-armed.", out statusMessage);
                    case "apex": return StartProtocol("steam://rungameid/1172470", "Launched Apex Legends via Steam with 0.500ms timer pre-armed.", out statusMessage);
                    case "dota2": return StartProtocol("steam://rungameid/570", "Launched Dota 2 via Steam with 0.500ms timer pre-armed.", out statusMessage);
                    case "fortnite": return StartProtocol("com.epicgames.launcher://apps/Fortnite?action=launch&silent=true", "Launched Fortnite via Epic Games with pre-armed timer.", out statusMessage);
                    case "genshin":
                        if (TryStartFile(detectedPath)) { statusMessage = "Launched Genshin Impact / Star Rail with pre-armed timer."; return true; }
                        statusMessage = "Genshin Impact executable not found."; return false;
                    case "minecraft":
                        if (!string.IsNullOrEmpty(detectedPath) && detectedPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && TryStartFile(detectedPath))
                        { statusMessage = "Launched Minecraft with pre-armed timer."; return true; }
                        return StartProtocol("minecraft:", "Launched Minecraft with pre-armed timer.", out statusMessage);
                }

                if (TryStartFile(detectedPath)) { statusMessage = string.Format("Launched {0} with pre-armed profile.", profile.Name); return true; }
                statusMessage = string.Format("Pre-armed {0}. Launch the game manually to engage active tracking.", profile.Name);
                return true;
            }
            catch (Exception ex) { Debug.WriteLine("[GameProcessLauncher] " + ex.Message); statusMessage = string.Format("Failed to launch {0}: {1}", profile.Name, ex.Message); return false; }
        }
    }
}
