using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace ZenithOptimizer.Services.Launcher
{
    public static class SteamGameDetector
    {
        private static readonly object _libCacheLock = new object();
        private static List<string> _cachedLibPaths;
        private static DateTime _libCacheUtc = DateTime.MinValue;

        public static void InvalidateCache() { lock (_libCacheLock) { _cachedLibPaths = null; _libCacheUtc = DateTime.MinValue; } }
        public static void WarmCache() { GetSteamLibraryPaths(); }

        public static bool IsSteamClientInstalled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                    if (key != null && key.GetValue("SteamExe") != null) return true;
                return File.Exists(@"C:\Program Files (x86)\Steam\steam.exe");
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
        }

        private static void AddUnique(List<string> list, HashSet<string> seen, string path)
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path) && seen.Add(path)) list.Add(path);
        }

        public static List<string> GetSteamLibraryPaths()
        {
            lock (_libCacheLock)
            {
                if (_cachedLibPaths != null && (DateTime.UtcNow - _libCacheUtc).TotalSeconds < 30.0) return new List<string>(_cachedLibPaths);
                var list = new List<string>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string steamPath = null;
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                        if (key != null && key.GetValue("SteamPath") != null) steamPath = key.GetValue("SteamPath").ToString().Replace('/', '\\');
                    if (string.IsNullOrEmpty(steamPath) || !Directory.Exists(steamPath)) steamPath = @"C:\Program Files (x86)\Steam";
                    if (Directory.Exists(steamPath))
                    {
                        AddUnique(list, seen, steamPath);
                        string vdf = Path.Combine(steamPath, @"steamapps\libraryfolders.vdf");
                        if (File.Exists(vdf))
                            foreach (string raw in File.ReadLines(vdf))
                            {
                                string t = raw.Trim();
                                if (!t.StartsWith("\"path\"", StringComparison.OrdinalIgnoreCase)) continue;
                                int q1 = t.IndexOf('"', 6), q2 = q1 >= 0 ? t.IndexOf('"', q1 + 1) : -1;
                                if (q2 > q1) AddUnique(list, seen, t.Substring(q1 + 1, q2 - q1 - 1).Replace(@"\\", @"\"));
                            }
                    }
                    foreach (DriveInfo d in DriveInfo.GetDrives())
                    {
                        try
                        {
                            if (!d.IsReady || d.DriveType != DriveType.Fixed) continue;
                            string r = d.RootDirectory.FullName;
                            AddUnique(list, seen, Path.Combine(r, "SteamLibrary"));
                            AddUnique(list, seen, Path.Combine(r, "Steam"));
                            AddUnique(list, seen, Path.Combine(r, @"Program Files (x86)\Steam"));
                        }
                        catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    }
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
                _cachedLibPaths = list; _libCacheUtc = DateTime.UtcNow;
                return new List<string>(list);
            }
        }

        public static bool DetectSteamGame(int steamAppId, out string detectedPath)
        {
            detectedPath = null;
            if (steamAppId <= 0) return false;
            foreach (string lib in GetSteamLibraryPaths())
            {
                string manifest = Path.Combine(lib, @"steamapps\appmanifest_" + steamAppId + ".acf");
                if (File.Exists(manifest)) { detectedPath = IconExtractor.ResolveExecutablePath(manifest) ?? manifest; return true; }
            }
            return false;
        }
    }
}
