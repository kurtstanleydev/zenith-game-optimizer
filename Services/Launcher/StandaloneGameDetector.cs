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
        private struct ShortcutEntry { public string FullPath, FileName; }

        private static readonly object _shortcutCacheLock = new object();
        private static List<ShortcutEntry> _cachedShortcuts;
        private static DateTime _shortcutCacheUtc = DateTime.MinValue;
        private const double ShortcutCacheTtlSeconds = 30.0;

        private static readonly string[] TekkenPaths = { @"C:\Games\TEKKEN 7\TekkenGame\Binaries\Win64\TekkenGame-Win64-Shipping.exe", @"C:\Games\TEKKEN 7\Tekken7.exe", @"D:\Games\TEKKEN 7\TekkenGame\Binaries\Win64\TekkenGame-Win64-Shipping.exe", @"D:\Games\TEKKEN 7\Tekken7.exe", @"C:\Games\TEKKEN 8\Polaris\Binaries\Win64\Polaris-Win64-Shipping.exe" };
        private static readonly string[] BloodbornePaths = { @"C:\Games\Bloodborne\bbport-windows\Play Bloodborne.exe", @"C:\Games\Bloodborne\bbport-windows\Bloodborne.exe", @"D:\Games\Bloodborne\bbport-windows\Play Bloodborne.exe", @"D:\Games\Bloodborne\bbport-windows\Bloodborne.exe", @"C:\Games\Bloodborne\Bloodborne.exe", @"D:\Games\Bloodborne\Bloodborne.exe" };
        private static readonly string[] Ac4Paths = { @"C:\Games\Assassins's Creed 4 - Black Flag\AC4BFSP.exe", @"C:\Games\Assassin's Creed IV Black Flag\AC4BFSP.exe", @"C:\Games\Assassin's Creed 4 Black Flag\AC4BFSP.exe", @"D:\Games\Assassins's Creed 4 - Black Flag\AC4BFSP.exe", @"D:\Games\Assassin's Creed IV Black Flag\AC4BFSP.exe", @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed IV Black Flag\AC4BFSP.exe" };
        private static readonly string[] MagicChessPaths = { @"C:\Program Files (x86)\MagicChessGoGo\MagicChessGoGo\MagicChessGoGo.exe", @"C:\Program Files (x86)\MagicChessGoGo\moontonmcgglauncher.exe", @"C:\Program Files\MagicChessGoGo\MagicChessGoGo\MagicChessGoGo.exe", @"C:\Program Files\MagicChessGoGo\moontonmcgglauncher.exe" };
        private static readonly string[] AcuPaths = { @"C:\Games\Assassin's Creed - Unity\ACU.exe", @"D:\Games\Assassin's Creed - Unity\ACU.exe", @"C:\Games\Assassin's Creed Unity\ACU.exe", @"D:\Games\Assassin's Creed Unity\ACU.exe", @"C:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed Unity\ACU.exe", @"D:\Program Files (x86)\Ubisoft\Ubisoft Game Launcher\games\Assassin's Creed Unity\ACU.exe" };
        private static readonly string[] HoyoPaths = { @"C:\Program Files\HoYoPlay\launcher.exe", @"C:\Program Files\Genshin Impact\launcher.exe", @"C:\Program Files\Genshin Impact\Genshin Impact Game\GenshinImpact.exe", @"C:\Program Files\Star Rail\Games\StarRail.exe" };

        public static void InvalidateCache() { lock (_shortcutCacheLock) { _cachedShortcuts = null; _shortcutCacheUtc = DateTime.MinValue; } }
        public static void WarmShortcutCache() { GetAllShortcutsCached(); }

        private static List<ShortcutEntry> GetAllShortcutsCached()
        {
            lock (_shortcutCacheLock)
            {
                if (_cachedShortcuts != null && (DateTime.UtcNow - _shortcutCacheUtc).TotalSeconds < ShortcutCacheTtlSeconds) return _cachedShortcuts;
                string up = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                string dt = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                string cdt = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
                string[] rawDirs = { Path.Combine(up, @"OneDrive\Desktop\Games"), Path.Combine(up, @"OneDrive\Desktop"), Path.Combine(dt, "Games"), dt, Path.Combine(cdt, "Games"), cdt, @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Riot Games", @"C:\Games", Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms) };

                var unique = new List<string>(rawDirs.Length);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string d in rawDirs) if (!string.IsNullOrEmpty(d) && seen.Add(d)) unique.Add(d);

                string[][] perDir = new string[unique.Count][];
                Parallel.For(0, unique.Count, idx =>
                {
                    try { if (Directory.Exists(unique[idx])) perDir[idx] = Directory.GetFiles(unique[idx], "*.lnk", SearchOption.TopDirectoryOnly); }
                    catch (Exception ex) { Debug.WriteLine(ex.Message); }
                });

                var found = new List<ShortcutEntry>(64);
                foreach (string[] files in perDir)
                    if (files != null) foreach (string f in files) found.Add(new ShortcutEntry { FullPath = f, FileName = Path.GetFileName(f) });

                _cachedShortcuts = found; _shortcutCacheUtc = DateTime.UtcNow;
                return found;
            }
        }

        public static string FindShortcut(params string[] patterns)
        {
            if (patterns == null || patterns.Length == 0) return null;
            var shortcuts = GetAllShortcutsCached();
            for (int i = 0; i < shortcuts.Count; i++)
                if (!string.IsNullOrEmpty(shortcuts[i].FileName))
                    for (int p = 0; p < patterns.Length; p++)
                        if (!string.IsNullOrEmpty(patterns[p]) && shortcuts[i].FileName.IndexOf(patterns[p], StringComparison.OrdinalIgnoreCase) >= 0)
                            return shortcuts[i].FullPath;
            return null;
        }

        private static string FindFirstExistingFile(string[] candidates)
        {
            for (int i = 0; i < candidates.Length; i++) if (File.Exists(candidates[i])) return candidates[i];
            return null;
        }

        public static bool DetectRoblox(out string detectedPath)
        {
            detectedPath = null;
            string sc = FindShortcut("Roblox Player");
            if (!string.IsNullOrEmpty(sc) && sc.IndexOf("Studio", StringComparison.OrdinalIgnoreCase) < 0) { detectedPath = sc; return true; }
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\roblox-player\shell\open\command"))
                {
                    string cmd = key != null ? Convert.ToString(key.GetValue(null)) : null;
                    int q1 = cmd != null ? cmd.IndexOf('"') : -1;
                    int q2 = q1 >= 0 ? cmd.IndexOf('"', q1 + 1) : -1;
                    if (q2 > q1) { string exe = cmd.Substring(q1 + 1, q2 - q1 - 1); if (File.Exists(exe)) { detectedPath = exe; return true; } }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            try
            {
                string versionsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\Versions");
                if (Directory.Exists(versionsDir))
                {
                    string newest = null; DateTime newestTime = DateTime.MinValue;
                    foreach (string dir in Directory.GetDirectories(versionsDir))
                    {
                        string cand = Path.Combine(dir, "RobloxPlayerBeta.exe");
                        if (!File.Exists(cand)) continue;
                        DateTime t = File.GetLastWriteTimeUtc(cand);
                        if (newest == null || t > newestTime) { newest = cand; newestTime = t; }
                    }
                    if (newest != null) { detectedPath = newest; return true; }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return false;
        }

        public static bool DetectTekken(string id, out string detectedPath)
        {
            detectedPath = FindShortcut("TEKKEN 7", "Tekken 7", "TEKKEN 8", "Tekken 8", "Tekken") ?? FindFirstExistingFile(TekkenPaths);
            return !string.IsNullOrEmpty(detectedPath) || SteamGameDetector.DetectSteamGame(id.Equals("tekken8", StringComparison.OrdinalIgnoreCase) ? 1778820 : 389730, out detectedPath);
        }

        public static bool DetectBloodborne(out string detectedPath) { detectedPath = FindShortcut("Play Bloodborne", "Bloodborne") ?? FindFirstExistingFile(BloodbornePaths); return !string.IsNullOrEmpty(detectedPath); }
        public static bool DetectAssassinCreedBlackFlag(out string detectedPath) { detectedPath = FindShortcut("Assassin's Creed IV", "Black Flag", "AC4BF") ?? FindFirstExistingFile(Ac4Paths); return !string.IsNullOrEmpty(detectedPath) || SteamGameDetector.DetectSteamGame(242050, out detectedPath); }
        public static bool DetectMagicChess(out string detectedPath) { detectedPath = FindShortcut("Magic Chess", "moontonmcgglauncher", "MagicChessGoGo") ?? FindFirstExistingFile(MagicChessPaths); return !string.IsNullOrEmpty(detectedPath); }
        public static bool DetectAssassinCreedUnity(out string detectedPath) { detectedPath = FindShortcut("Assassin's Creed Unity", "ACU", "AC Unity") ?? FindFirstExistingFile(AcuPaths); return !string.IsNullOrEmpty(detectedPath) || SteamGameDetector.DetectSteamGame(289650, out detectedPath); }
        public static bool DetectGenshin(out string detectedPath) { detectedPath = FindFirstExistingFile(HoyoPaths); return !string.IsNullOrEmpty(detectedPath); }

        public static bool DetectFortnite(out string detectedPath)
        {
            detectedPath = null;
            const string fnExe = @"C:\Program Files\Epic Games\Fortnite\FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe";
            if (File.Exists(fnExe)) { detectedPath = fnExe; return true; }
            const string manifests = @"C:\ProgramData\Epic\EpicGamesLauncher\Data\Manifests";
            if (Directory.Exists(manifests))
            {
                try { foreach (string f in Directory.GetFiles(manifests, "*.item")) if (File.ReadAllText(f).IndexOf("Fortnite", StringComparison.OrdinalIgnoreCase) >= 0) { detectedPath = f; return true; } }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
            }
            return false;
        }

        private static string FindWuWaInDir(string dir, bool clientOnly)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
            string[] rels = clientOnly
                ? new[] { @"Wuthering Waves Game\Client\Binaries\Win64\Client-Win64-Shipping.exe", @"Client\Binaries\Win64\Client-Win64-Shipping.exe", "Client-Win64-Shipping.exe" }
                : new[] { "Wuthering Waves.exe", "launcher.exe", @"Wuthering Waves Game\Wuthering Waves.exe", @"Wuthering Waves Game\Client\Binaries\Win64\Client-Win64-Shipping.exe", @"Client\Binaries\Win64\Client-Win64-Shipping.exe" };
            foreach (string r in rels) if (File.Exists(Path.Combine(dir, r))) return Path.Combine(dir, r);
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
                    foreach (string s in new[] { "Wuthering Waves", @"Program Files\Wuthering Waves", @"Program Files (x86)\Wuthering Waves", @"Games\Wuthering Waves" })
                        if ((hit = FindWuWaInDir(Path.Combine(root, s), clientOnly)) != null) return hit;
                    foreach (string er in new[] { @"Program Files\Epic Games", "Epic Games" })
                        if (Directory.Exists(Path.Combine(root, er)))
                            foreach (string sub in Directory.GetDirectories(Path.Combine(root, er), "Wuthering*"))
                                if ((hit = FindWuWaInDir(sub, clientOnly)) != null) return hit;
                }
            }
            catch (Exception ex) { Debug.WriteLine("[StandaloneDetector] WuWa drive: " + ex.Message); }

            foreach (RegistryKey hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
                foreach (string rk in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                    try
                    {
                        using (RegistryKey parent = hive.OpenSubKey(rk))
                            if (parent != null)
                                foreach (string name in parent.GetSubKeyNames())
                                    using (RegistryKey sub = parent.OpenSubKey(name))
                                    {
                                        string dn = sub != null ? (name + "|" + (sub.GetValue("DisplayName") ?? "")) : "";
                                        if (dn.IndexOf("Wuthering Waves", StringComparison.OrdinalIgnoreCase) < 0 && dn.IndexOf("KRLauncher", StringComparison.OrdinalIgnoreCase) < 0) continue;
                                        foreach (string vn in new[] { "InstallLocation", "InstallPath", "DisplayIcon" })
                                        {
                                            string raw = Convert.ToString(sub.GetValue(vn));
                                            if (string.IsNullOrEmpty(raw)) continue;
                                            raw = (vn == "DisplayIcon" && raw.IndexOf(',') > 0 ? raw.Substring(0, raw.IndexOf(',')) : raw).Trim().Trim('"');
                                            if ((hit = FindWuWaInDir(File.Exists(raw) ? Path.GetDirectoryName(raw) : raw, clientOnly)) != null) return hit;
                                            if (!clientOnly && raw.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(raw)) return raw;
                                        }
                                    }
                    }
                    catch (Exception ex) { Debug.WriteLine("[StandaloneDetector] WuWa reg: " + ex.Message); }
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
            string steamPath = null, hit = ScanWuWaLocations(true);
            if (hit != null || !SteamGameDetector.DetectSteamGame(3513350, out steamPath) || string.IsNullOrEmpty(steamPath)) return hit;
            string dir = Directory.Exists(steamPath) ? steamPath : Path.GetDirectoryName(steamPath);
            return string.IsNullOrEmpty(dir) ? null : (FindWuWaInDir(dir, true) ?? FindWuWaInDir(Path.Combine(dir, @"common\Wuthering Waves"), true));
        }

        public static bool DetectMinecraft(out string detectedPath)
        {
            detectedPath = null;
            const string mcLauncher = @"C:\Program Files (x86)\Minecraft Launcher\MinecraftLauncher.exe";
            if (File.Exists(mcLauncher)) { detectedPath = mcLauncher; return true; }
            string dotMc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
            if (Directory.Exists(dotMc)) { detectedPath = dotMc; return true; }
            try { using (RegistryKey key = Registry.ClassesRoot.OpenSubKey("minecraft")) if (key != null) { detectedPath = "minecraft:// protocol"; return true; } }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return false;
        }

        public static bool DetectCustomGame(GameProfile profile, out string detectedPath)
        {
            detectedPath = null;
            if (profile == null || !profile.IsCustom) return false;
            if (!string.IsNullOrEmpty(profile.DetectedExecutablePath) && File.Exists(profile.DetectedExecutablePath)) { detectedPath = profile.DetectedExecutablePath; return true; }
            if (!string.IsNullOrEmpty(profile.Name)) { string sc = FindShortcut(profile.Name); if (!string.IsNullOrEmpty(sc)) { detectedPath = sc; return true; } }
            Process active;
            if (GameLauncherService.IsGameRunning(profile, out active))
            {
                try
                {
                    string mod = null;
                    try { mod = active.MainModule != null ? active.MainModule.FileName : null; } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    detectedPath = (!string.IsNullOrEmpty(mod) && File.Exists(mod)) ? mod : ("Active Process: " + active.ProcessName);
                    return true;
                }
                finally { active.Dispose(); }
            }
            return string.IsNullOrEmpty(profile.DetectedExecutablePath) && profile.ProcessNames != null && profile.ProcessNames.Count > 0;
        }
    }
}
