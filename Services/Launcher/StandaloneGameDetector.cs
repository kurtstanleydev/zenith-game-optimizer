using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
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

                string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string commonDesktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

                var rawDirs = new string[]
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

                var uniqueDirs = new List<string>(rawDirs.Length);
                var seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int d = 0; d < rawDirs.Length; d++)
                {
                    if (!string.IsNullOrEmpty(rawDirs[d]) && seenDirs.Add(rawDirs[d]))
                    {
                        uniqueDirs.Add(rawDirs[d]);
                    }
                }

                string[][] perDirFiles = new string[uniqueDirs.Count][];
                Parallel.For(0, uniqueDirs.Count, delegate(int idx)
                {
                    string dir = uniqueDirs[idx];
                    try
                    {
                        if (Directory.Exists(dir))
                        {
                            perDirFiles[idx] = Directory.GetFiles(dir, "*.lnk", SearchOption.TopDirectoryOnly);
                        }
                    }
                    catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                });

                var found = new List<ShortcutEntry>(64);
                for (int d = 0; d < perDirFiles.Length; d++)
                {
                    string[] files = perDirFiles[d];
                    if (files == null || files.Length == 0) continue;
                    for (int i = 0; i < files.Length; i++)
                    {
                        found.Add(new ShortcutEntry
                        {
                            FullPath = files[i],
                            FileName = Path.GetFileName(files[i])
                        });
                    }
                }

                _cachedShortcuts = found;
                _shortcutCacheUtc = DateTime.UtcNow;
                return found;
            }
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
            string sc = FindShortcut("Roblox Player");
            if (!string.IsNullOrEmpty(sc) && sc.IndexOf("Studio", StringComparison.OrdinalIgnoreCase) < 0)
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
                    string newest = null;
                    DateTime newestTime = DateTime.MinValue;
                    string[] versionDirs = Directory.GetDirectories(versionsDir);
                    for (int i = 0; i < versionDirs.Length; i++)
                    {
                        string candidate = Path.Combine(versionDirs[i], "RobloxPlayerBeta.exe");
                        if (!File.Exists(candidate)) continue;
                        DateTime t = File.GetLastWriteTimeUtc(candidate);
                        if (newest == null || t > newestTime)
                        {
                            newest = candidate;
                            newestTime = t;
                        }
                    }
                    if (newest != null)
                    {
                        detectedPath = newest;
                        return true;
                    }
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }

            return false;
        }

        private static readonly string[] TekkenPaths = new string[]
        {
            @"C:\Games\TEKKEN 7\TekkenGame\Binaries\Win64\TekkenGame-Win64-Shipping.exe",
            @"C:\Games\TEKKEN 7\Tekken7.exe",
            @"D:\Games\TEKKEN 7\TekkenGame\Binaries\Win64\TekkenGame-Win64-Shipping.exe",
            @"D:\Games\TEKKEN 7\Tekken7.exe",
            @"C:\Games\TEKKEN 8\Polaris\Binaries\Win64\Polaris-Win64-Shipping.exe"
        };

        private static readonly string[] BloodbornePaths = new string[]
        {
            @"C:\Games\Bloodborne\bbport-windows\Play Bloodborne.exe",
            @"C:\Games\Bloodborne\bbport-windows\Bloodborne.exe",
            @"D:\Games\Bloodborne\bbport-windows\Play Bloodborne.exe",
            @"D:\Games\Bloodborne\bbport-windows\Bloodborne.exe",
            @"C:\Games\Bloodborne\Bloodborne.exe",
            @"D:\Games\Bloodborne\Bloodborne.exe"
        };

        private static readonly string[] Ac4Paths = new string[]
        {
            @"C:\Games\Assassins's Creed 4 - Black Flag\AC4BFSP.exe",
            @"C:\Games\Assassin's Creed IV Black Flag\AC4BFSP.exe",
            @"C:\Games\Assassin's Creed 4 Black Flag\AC4BFSP.exe",
            @"D:\Games\Assassins's Creed 4 - Black Flag\AC4BFSP.exe",
            @"D:\Games\Assassin's Creed IV Black Flag\AC4BFSP.exe",
            @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed IV Black Flag\AC4BFSP.exe"
        };

        private static readonly string[] MagicChessPaths = new string[]
        {
            @"C:\Program Files (x86)\MagicChessGoGo\MagicChessGoGo\MagicChessGoGo.exe",
            @"C:\Program Files (x86)\MagicChessGoGo\moontonmcgglauncher.exe",
            @"C:\Program Files\MagicChessGoGo\MagicChessGoGo\MagicChessGoGo.exe",
            @"C:\Program Files\MagicChessGoGo\moontonmcgglauncher.exe"
        };

        private static readonly string[] AcuPaths = new string[]
        {
            @"C:\Games\Assassin's Creed - Unity\ACU.exe",
            @"D:\Games\Assassin's Creed - Unity\ACU.exe",
            @"C:\Games\Assassin's Creed Unity\ACU.exe",
            @"D:\Games\Assassin's Creed Unity\ACU.exe",
            @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed Unity\ACU.exe",
            @"D:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed Unity\ACU.exe"
        };

        private static readonly string[] HoyoPaths = new string[]
        {
            @"C:\Program Files\HoYoPlay\launcher.exe",
            @"C:\Program Files\Genshin Impact\launcher.exe",
            @"C:\Program Files\Genshin Impact\Genshin Impact Game\GenshinImpact.exe",
            @"C:\Program Files\Star Rail\Games\StarRail.exe"
        };

        private static string FindFirstExistingFile(string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i])) return candidates[i];
            }
            return null;
        }

        public static bool DetectTekken(string id, out string detectedPath)
        {
            detectedPath = FindShortcut("TEKKEN 7", "Tekken 7", "TEKKEN 8", "Tekken 8", "Tekken")
                ?? FindFirstExistingFile(TekkenPaths);
            if (!string.IsNullOrEmpty(detectedPath)) return true;

            int sId = id.Equals("tekken8", StringComparison.OrdinalIgnoreCase) ? 1778820 : 389730;
            return SteamGameDetector.DetectSteamGame(sId, out detectedPath);
        }

        public static bool DetectBloodborne(out string detectedPath)
        {
            detectedPath = FindShortcut("Play Bloodborne", "Bloodborne") ?? FindFirstExistingFile(BloodbornePaths);
            return !string.IsNullOrEmpty(detectedPath);
        }

        public static bool DetectAssassinCreedBlackFlag(out string detectedPath)
        {
            detectedPath = FindShortcut("Assassin's Creed IV", "Black Flag", "AC4BF") ?? FindFirstExistingFile(Ac4Paths);
            if (!string.IsNullOrEmpty(detectedPath)) return true;
            return SteamGameDetector.DetectSteamGame(242050, out detectedPath);
        }

        public static bool DetectMagicChess(out string detectedPath)
        {
            detectedPath = FindShortcut("Magic Chess", "moontonmcgglauncher", "MagicChessGoGo") ?? FindFirstExistingFile(MagicChessPaths);
            return !string.IsNullOrEmpty(detectedPath);
        }

        public static bool DetectAssassinCreedUnity(out string detectedPath)
        {
            detectedPath = FindShortcut("Assassin's Creed Unity", "ACU", "AC Unity") ?? FindFirstExistingFile(AcuPaths);
            if (!string.IsNullOrEmpty(detectedPath)) return true;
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
                    for (int i = 0; i < items.Length; i++)
                    {
                        string text = File.ReadAllText(items[i]);
                        if (text.IndexOf("Fortnite", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            detectedPath = items[i];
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
            detectedPath = FindFirstExistingFile(HoyoPaths);
            return !string.IsNullOrEmpty(detectedPath);
        }

        private static string FindWuWaInDir(string dir, bool clientOnly)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
            string[] rels = clientOnly
                ? new string[] { @"Wuthering Waves Game\Client\Binaries\Win64\Client-Win64-Shipping.exe", @"Client\Binaries\Win64\Client-Win64-Shipping.exe", "Client-Win64-Shipping.exe" }
                : new string[] { "Wuthering Waves.exe", "launcher.exe", @"Wuthering Waves Game\Wuthering Waves.exe", @"Wuthering Waves Game\Client\Binaries\Win64\Client-Win64-Shipping.exe", @"Client\Binaries\Win64\Client-Win64-Shipping.exe" };
            foreach (string r in rels)
                if (File.Exists(Path.Combine(dir, r))) return Path.Combine(dir, r);
            return null;
        }

        private static string ScanWuWaLocations(bool clientOnly)
        {
            string hit;
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    string root = d.RootDirectory.FullName;
                    foreach (string s in new string[] { "Wuthering Waves", @"Program Files\Wuthering Waves", @"Program Files (x86)\Wuthering Waves", @"Games\Wuthering Waves" })
                        if ((hit = FindWuWaInDir(Path.Combine(root, s), clientOnly)) != null) return hit;
                    foreach (string er in new string[] { @"Program Files\Epic Games", "Epic Games" })
                        if (Directory.Exists(Path.Combine(root, er)))
                            foreach (string sub in Directory.GetDirectories(Path.Combine(root, er), "Wuthering*"))
                                if ((hit = FindWuWaInDir(sub, clientOnly)) != null) return hit;
                }
            }
            catch (Exception exDiag) { Debug.WriteLine("[StandaloneDetector] WuWa drive scan: " + exDiag.Message); }

            foreach (RegistryKey hive in new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser })
                foreach (string rk in new string[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                    try
                    {
                        using (RegistryKey parent = hive.OpenSubKey(rk))
                            if (parent != null)
                                foreach (string name in parent.GetSubKeyNames())
                                    using (RegistryKey sub = parent.OpenSubKey(name))
                                    {
                                        string dn = sub != null ? (name + "|" + (sub.GetValue("DisplayName") ?? "")) : "";
                                        if (dn.IndexOf("Wuthering Waves", StringComparison.OrdinalIgnoreCase) < 0 && dn.IndexOf("KRLauncher", StringComparison.OrdinalIgnoreCase) < 0) continue;
                                        foreach (string vn in new string[] { "InstallLocation", "InstallPath", "DisplayIcon" })
                                        {
                                            string raw = Convert.ToString(sub.GetValue(vn));
                                            if (string.IsNullOrEmpty(raw)) continue;
                                            raw = (vn == "DisplayIcon" && raw.IndexOf(',') > 0 ? raw.Substring(0, raw.IndexOf(',')) : raw).Trim().Trim('"');
                                            if ((hit = FindWuWaInDir(File.Exists(raw) ? Path.GetDirectoryName(raw) : raw, clientOnly)) != null) return hit;
                                            if (!clientOnly && raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(raw)) return raw;
                                        }
                                    }
                    }
                    catch (Exception exDiag) { Debug.WriteLine("[StandaloneDetector] WuWa reg scan: " + exDiag.Message); }
            return null;
        }

        public static bool DetectWutheringWaves(out string detectedPath)
        {
            if (!string.IsNullOrEmpty(detectedPath = ScanWuWaLocations(false))) return true;
            if (SteamGameDetector.DetectSteamGame(3513350, out detectedPath)) return true;
            return !string.IsNullOrEmpty(detectedPath = FindShortcut("Wuthering Waves", "KRLauncher"));
        }

        public static string FindWutheringWavesClientExe()
        {
            string steamPath = null;
            string hit = ScanWuWaLocations(true);
            if (hit != null || !SteamGameDetector.DetectSteamGame(3513350, out steamPath) || string.IsNullOrEmpty(steamPath)) return hit;
            string dir = Directory.Exists(steamPath) ? steamPath : Path.GetDirectoryName(steamPath);
            return string.IsNullOrEmpty(dir) ? null : (FindWuWaInDir(dir, true) ?? FindWuWaInDir(Path.Combine(dir, @"common\Wuthering Waves"), true));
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
