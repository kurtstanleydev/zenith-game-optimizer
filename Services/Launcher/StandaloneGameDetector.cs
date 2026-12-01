using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using ZenithOptimizer.Models;

namespace ZenithOptimizer.Services.Launcher
{
    public static class StandaloneGameDetector
    {
        private struct ShortcutEntry
        {
            public string FullPath;
            public string FileName;
        }

        private static readonly object _shortcutCacheLock = new object();
        private static List<ShortcutEntry> _cachedShortcuts = null;
        private static DateTime _shortcutCacheUtc = DateTime.MinValue;
        private const double ShortcutCacheTtlSeconds = 30.0;

        public static void InvalidateCache()
        {
            lock (_shortcutCacheLock)
            {
                _cachedShortcuts = null;
                _shortcutCacheUtc = DateTime.MinValue;
            }
        }

        public static void WarmShortcutCache()
        {
            GetAllShortcutsCached();
        }

        private static List<ShortcutEntry> GetAllShortcutsCached()
        {
            lock (_shortcutCacheLock)
            {
                if (_cachedShortcuts != null && (DateTime.UtcNow - _shortcutCacheUtc).TotalSeconds < ShortcutCacheTtlSeconds)
                {
                    return _cachedShortcuts;
                }
            }

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string commonDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

            var searchDirs = new string[]
            {
                Path.Combine(userProfile, @"OneDrive\Desktop\Games"),
                Path.Combine(userProfile, @"OneDrive\Desktop"),
                Path.Combine(desktop, "Games"),
                desktop,
                Path.Combine(commonDesktop, "Games"),
                commonDesktop,
                @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Riot Games",
                @"C:\Games",
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms)
            };

            var found = new List<ShortcutEntry>(64);
            var seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int d = 0; d < searchDirs.Length; d++)
            {
                string dir = searchDirs[d];
                if (string.IsNullOrEmpty(dir) || !seenDirs.Add(dir) || !Directory.Exists(dir)) continue;
                try
                {
                    string[] files = Directory.GetFiles(dir, "*.lnk", SearchOption.TopDirectoryOnly);
                    if (files != null && files.Length > 0)
                    {
                        for (int i = 0; i < files.Length; i++)
                        {
                            found.Add(new ShortcutEntry
                            {
                                FullPath = files[i],
                                FileName = Path.GetFileName(files[i])
                            });
                        }
                    }
                }
                catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
            }

            lock (_shortcutCacheLock)
            {
                _cachedShortcuts = found;
                _shortcutCacheUtc = DateTime.UtcNow;
            }
            return found;
        }

        public static string FindShortcut(params string[] patterns)
        {
            if (patterns == null || patterns.Length == 0) return null;

            List<ShortcutEntry> shortcuts = GetAllShortcutsCached();
            for (int i = 0; i < shortcuts.Count; i++)
            {
                string fname = shortcuts[i].FileName;
                if (string.IsNullOrEmpty(fname)) continue;
                for (int p = 0; p < patterns.Length; p++)
                {
                    string pat = patterns[p];
                    if (!string.IsNullOrEmpty(pat) && fname.IndexOf(pat, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return shortcuts[i].FullPath;
                    }
                }
            }
            return null;
        }

        public static bool DetectRoblox(out string detectedPath)
        {
            detectedPath = null;
            string sc = FindShortcut("Roblox Player", "Roblox");
            if (!string.IsNullOrEmpty(sc))
            {
                detectedPath = sc;
                return true;
            }

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\roblox-player\shell\open\command"))
                {
                    if (key != null)
                    {
                        object cmdVal = key.GetValue(null);
                        if (cmdVal != null)
                        {
                            string cmd = cmdVal.ToString();
                            int firstQuote = cmd.IndexOf('"');
                            if (firstQuote >= 0)
                            {
                                int secondQuote = cmd.IndexOf('"', firstQuote + 1);
                                if (secondQuote > firstQuote)
                                {
                                    string exe = cmd.Substring(firstQuote + 1, secondQuote - firstQuote - 1);
                                    if (File.Exists(exe))
                                    {
                                        detectedPath = exe;
                                        return true;
                                    }
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }

            try
            {
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string versionsDir = Path.Combine(localApp, @"Roblox\Versions");
                if (Directory.Exists(versionsDir))
                {
                    string[] exes = Directory.GetFiles(versionsDir, "RobloxPlayerBeta.exe", SearchOption.AllDirectories);
                    if (exes != null && exes.Length > 0)
                    {
                        string newest = exes[0];
                        DateTime newestTime = File.GetLastWriteTimeUtc(newest);
                        for (int i = 1; i < exes.Length; i++)
                        {
                            DateTime t = File.GetLastWriteTimeUtc(exes[i]);
                            if (t > newestTime)
                            {
                                newest = exes[i];
                                newestTime = t;
                            }
                        }
                        detectedPath = newest;
                        return true;
                    }
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }

            return false;
        }

        public static bool DetectTekken(string id, out string detectedPath)
        {
            detectedPath = null;
            string sc = FindShortcut("TEKKEN 7", "Tekken 7", "TEKKEN 8", "Tekken 8", "Tekken");
            if (!string.IsNullOrEmpty(sc))
            {
                detectedPath = sc;
                return true;
            }

            string[] tekkenPaths = new string[]
            {
                @"C:\Games\TEKKEN 7\TekkenGame\Binaries\Win64\TekkenGame-Win64-Shipping.exe",
                @"C:\Games\TEKKEN 7\Tekken7.exe",
                @"D:\Games\TEKKEN 7\TekkenGame\Binaries\Win64\TekkenGame-Win64-Shipping.exe",
                @"D:\Games\TEKKEN 7\Tekken7.exe",
                @"C:\Games\TEKKEN 8\Polaris\Binaries\Win64\Polaris-Win64-Shipping.exe"
            };

            foreach (string p in tekkenPaths)
            {
                if (File.Exists(p))
                {
                    detectedPath = p;
                    return true;
                }
            }

            int sId = id.Equals("tekken8", StringComparison.OrdinalIgnoreCase) ? 1778820 : 389730;
            return SteamGameDetector.DetectSteamGame(sId, out detectedPath);
        }

        public static bool DetectBloodborne(out string detectedPath)
        {
            detectedPath = null;
            string sc = FindShortcut("Play Bloodborne", "Bloodborne");
            if (!string.IsNullOrEmpty(sc))
            {
                detectedPath = sc;
                return true;
            }

            string[] bbPaths = new string[]
            {
                @"C:\Games\Bloodborne\bbport-windows\Play Bloodborne.exe",
                @"C:\Games\Bloodborne\bbport-windows\Bloodborne.exe",
                @"D:\Games\Bloodborne\bbport-windows\Play Bloodborne.exe",
                @"D:\Games\Bloodborne\bbport-windows\Bloodborne.exe",
                @"C:\Games\Bloodborne\Bloodborne.exe",
                @"D:\Games\Bloodborne\Bloodborne.exe"
            };

            foreach (string p in bbPaths)
            {
                if (File.Exists(p))
                {
                    detectedPath = p;
                    return true;
                }
            }

            return false;
        }

        public static bool DetectAssassinCreedBlackFlag(out string detectedPath)
        {
            detectedPath = null;
            string sc = FindShortcut("Assassin's Creed IV", "Black Flag", "AC4BF");
            if (!string.IsNullOrEmpty(sc))
            {
                detectedPath = sc;
                return true;
            }

            string[] ac4Paths = new string[]
            {
                @"C:\Games\Assassins's Creed 4 - Black Flag\AC4BFSP.exe",
                @"C:\Games\Assassin's Creed IV Black Flag\AC4BFSP.exe",
                @"C:\Games\Assassin's Creed 4 Black Flag\AC4BFSP.exe",
                @"D:\Games\Assassins's Creed 4 - Black Flag\AC4BFSP.exe",
                @"D:\Games\Assassin's Creed IV Black Flag\AC4BFSP.exe",
                @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed IV Black Flag\AC4BFSP.exe"
            };

            foreach (string p in ac4Paths)
            {
                if (File.Exists(p))
                {
                    detectedPath = p;
                    return true;
                }
            }

            return SteamGameDetector.DetectSteamGame(242050, out detectedPath);
        }

        public static bool DetectMagicChess(out string detectedPath)
        {
            detectedPath = null;
            string sc = FindShortcut("Magic Chess", "moontonmcgglauncher", "MagicChessGoGo");
            if (!string.IsNullOrEmpty(sc))
            {
                detectedPath = sc;
                return true;
            }

            string[] mcPaths = new string[]
            {
                @"C:\Program Files (x86)\MagicChessGoGo\MagicChessGoGo\MagicChessGoGo.exe",
                @"C:\Program Files (x86)\MagicChessGoGo\moontonmcgglauncher.exe",
                @"C:\Program Files\MagicChessGoGo\MagicChessGoGo\MagicChessGoGo.exe",
                @"C:\Program Files\MagicChessGoGo\moontonmcgglauncher.exe"
            };

            foreach (string p in mcPaths)
            {
                if (File.Exists(p))
                {
                    detectedPath = p;
                    return true;
                }
            }

            return false;
        }
        public static bool DetectAssassinCreedUnity(out string detectedPath)
        {
            detectedPath = null;
            string sc = FindShortcut("Assassin's Creed Unity", "ACU", "AC Unity");
            if (!string.IsNullOrEmpty(sc))
            {
                detectedPath = sc;
                return true;
            }

            string[] acuPaths = new string[]
            {
                @"C:\Games\Assassin's Creed - Unity\ACU.exe",
                @"D:\Games\Assassin's Creed - Unity\ACU.exe",
                @"C:\Games\Assassin's Creed Unity\ACU.exe",
                @"D:\Games\Assassin's Creed Unity\ACU.exe",
                @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed Unity\ACU.exe",
                @"D:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed Unity\ACU.exe"
            };

            foreach (string p in acuPaths)
            {
                if (File.Exists(p))
                {
                    detectedPath = p;
                    return true;
                }
            }

            return SteamGameDetector.DetectSteamGame(289650, out detectedPath);
        }

        public static bool DetectFortnite(out string detectedPath)
        {
            detectedPath = null;
            string fnExe = @"C:\Program Files\Epic Games\Fortnite\FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe";
            if (File.Exists(fnExe))
            {
                detectedPath = fnExe;
                return true;
            }

            string epicManifests = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";
            if (Directory.Exists(epicManifests))
            {
                try
                {
                    string[] items = Directory.GetFiles(epicManifests, "*.item");
                    foreach (string item in items)
                    {
                        string text = File.ReadAllText(item);
                        if (text.IndexOf("Fortnite", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            detectedPath = item;
                            return true;
                        }
                    }
                }
                catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
            }

            return false;
        }

        public static bool DetectGenshin(out string detectedPath)
        {
            detectedPath = null;
            string[] hoyoPaths = new string[]
            {
                @"C:\Program Files\HoYoPlay\launcher.exe",
                @"C:\Program Files\Genshin Impact\launcher.exe",
                @"C:\Program Files\Genshin Impact\Genshin Impact Game\GenshinImpact.exe",
                @"C:\Program Files\Star Rail\Games\StarRail.exe"
            };

            foreach (string hp in hoyoPaths)
            {
                if (File.Exists(hp))
                {
                    detectedPath = hp;
                    return true;
                }
            }

            return false;
        }

        public static bool DetectMinecraft(out string detectedPath)
        {
            detectedPath = null;
            string mcLauncher = @"C:\Program Files (x86)\Minecraft Launcher\MinecraftLauncher.exe";
            if (File.Exists(mcLauncher))
            {
                detectedPath = mcLauncher;
                return true;
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dotMc = Path.Combine(appData, ".minecraft");
            if (Directory.Exists(dotMc))
            {
                detectedPath = dotMc;
                return true;
            }

            try
            {
                using (RegistryKey key = Registry.ClassesRoot.OpenSubKey("minecraft"))
                {
                    if (key != null)
                    {
                        detectedPath = "minecraft:// protocol";
                        return true;
                    }
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }

            return false;
        }

        public static bool DetectCustomGame(GameProfile profile, out string detectedPath)
        {
            detectedPath = null;
            if (profile == null || !profile.IsCustom) return false;

            if (!string.IsNullOrEmpty(profile.DetectedExecutablePath))
            {
                if (File.Exists(profile.DetectedExecutablePath))
                {
                    detectedPath = profile.DetectedExecutablePath;
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(profile.Name))
            {
                string sc = FindShortcut(profile.Name);
                if (!string.IsNullOrEmpty(sc))
                {
                    detectedPath = sc;
                    return true;
                }
            }

            Process active;
            if (GameLauncherService.IsGameRunning(profile, out active))
            {
                try
                {
                    string modulePath = null;
                    try { modulePath = active.MainModule != null ? active.MainModule.FileName : null; }
                    catch (Exception exMod) { Debug.WriteLine(exMod.Message); }
                    detectedPath = !string.IsNullOrEmpty(modulePath) && File.Exists(modulePath)
                        ? modulePath
                        : ("Active Process: " + active.ProcessName);
                    return true;
                }
                finally
                {
                    active.Dispose();
                }
            }

            // User-added custom process profiles remain visible even when the process is not currently running
            if (string.IsNullOrEmpty(profile.DetectedExecutablePath) && profile.ProcessNames != null && profile.ProcessNames.Count > 0)
            {
                return true;
            }

            return false;
        }
    }
}
