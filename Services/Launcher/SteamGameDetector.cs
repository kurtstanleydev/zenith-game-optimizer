using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;

namespace ZenithOptimizer.Services.Launcher
{
    public static class SteamGameDetector
    {
        private static readonly object _libCacheLock = new object();
        private static List<string> _cachedLibPaths = null;
        private static DateTime _libCacheUtc = DateTime.MinValue;
        private const double LibCacheTtlSeconds = 30.0;

        public static void InvalidateCache()
        {
            lock (_libCacheLock)
            {
                _cachedLibPaths = null;
                _libCacheUtc = DateTime.MinValue;
            }
        }

        public static void WarmCache()
        {
            GetSteamLibraryPaths();
        }

        public static bool IsSteamClientInstalled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (key != null && key.GetValue("SteamExe") != null) return true;
                }
                return File.Exists(@"C:\Program Files (x86)\Steam\steam.exe");
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); return false; }
        }

        private static void AddUniquePath(List<string> list, HashSet<string> seen, string path)
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path) && seen.Add(path))
            {
                list.Add(path);
            }
        }

        public static List<string> GetSteamLibraryPaths()
        {
            lock (_libCacheLock)
            {
                if (_cachedLibPaths != null && (DateTime.UtcNow - _libCacheUtc).TotalSeconds < LibCacheTtlSeconds)
                {
                    return new List<string>(_cachedLibPaths);
                }

                var list = new List<string>();
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string steamPath = null;
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                    {
                        if (key != null)
                        {
                            object val = key.GetValue("SteamPath");
                            if (val != null) steamPath = val.ToString().Replace('/', '\\');
                        }
                    }

                    bool steamDirExists = !string.IsNullOrEmpty(steamPath) && Directory.Exists(steamPath);
                    if (!steamDirExists)
                    {
                        steamPath = @"C:\Program Files (x86)\Steam";
                        steamDirExists = Directory.Exists(steamPath);
                    }

                    if (steamDirExists)
                    {
                        if (seen.Add(steamPath)) list.Add(steamPath);
                        string vdfPath = Path.Combine(steamPath, @"steamapps\libraryfolders.vdf");
                        if (File.Exists(vdfPath))
                        {
                            string[] lines = File.ReadAllLines(vdfPath);
                            for (int i = 0; i < lines.Length; i++)
                            {
                                string trimmed = lines[i].Trim();
                                if (trimmed.StartsWith("\"path\"", StringComparison.OrdinalIgnoreCase))
                                {
                                    int firstQuote = trimmed.IndexOf('"', 6);
                                    if (firstQuote >= 0)
                                    {
                                        int secondQuote = trimmed.IndexOf('"', firstQuote + 1);
                                        if (secondQuote > firstQuote)
                                        {
                                            string p = trimmed.Substring(firstQuote + 1, secondQuote - firstQuote - 1).Replace(@"\\", @"\");
                                            AddUniquePath(list, seen, p);
                                        }
                                    }
                                }
                            }
                        }
                    }

                    foreach (DriveInfo drive in DriveInfo.GetDrives())
                    {
                        try
                        {
                            if (drive.IsReady && drive.DriveType == DriveType.Fixed)
                            {
                                string root = drive.RootDirectory.FullName;
                                AddUniquePath(list, seen, Path.Combine(root, "SteamLibrary"));
                                AddUniquePath(list, seen, Path.Combine(root, "Steam"));
                                AddUniquePath(list, seen, Path.Combine(root, @"Program Files (x86)\Steam"));
                            }
                        }
                        catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
                    }
                }
                catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }

                _cachedLibPaths = list;
                _libCacheUtc = DateTime.UtcNow;
                return new List<string>(list);
            }
        }

        public static bool DetectSteamGame(int steamAppId, out string detectedPath)
        {
            detectedPath = null;
            if (steamAppId <= 0) return false;

            List<string> libraryPaths = GetSteamLibraryPaths();
            foreach (string libPath in libraryPaths)
            {
                string manifest = Path.Combine(libPath, @"steamapps\appmanifest_" + steamAppId.ToString() + ".acf");
                if (File.Exists(manifest))
                {
                    string resolved = IconExtractor.ResolveExecutablePath(manifest);
                    detectedPath = !string.IsNullOrEmpty(resolved) ? resolved : manifest;
                    return true;
                }
            }

            return false;
        }
    }
}
