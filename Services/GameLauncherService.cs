using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Media;
using ZenithOptimizer.Models;
using ZenithOptimizer.Services.Launcher;

namespace ZenithOptimizer.Services
{
    public static class GameLauncherService
    {
        private class CachedScanEntry
        {
            public bool IsInstalled;
            public string DetectedPath;
            public DateTime ScannedUtc;
        }

        private const double ScanCacheTtlSeconds = 30.0;
        private static readonly object _scanCacheLock = new object();
        private static readonly Dictionary<string, CachedScanEntry> _scanCache = new Dictionary<string, CachedScanEntry>(StringComparer.OrdinalIgnoreCase);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private const int SW_RESTORE = 9;

        public static void InvalidateScanCache()
        {
            lock (_scanCacheLock)
            {
                _scanCache.Clear();
            }
            StandaloneGameDetector.InvalidateCache();
            SteamGameDetector.InvalidateCache();
            RiotGameDetector.InvalidateCache();
        }

        public static bool BringWindowToForeground(Process process)
        {
            if (process == null) return false;
            try
            {
                IntPtr handle = process.MainWindowHandle;
                if (handle != IntPtr.Zero)
                {
                    ShowWindow(handle, SW_RESTORE);
                    return SetForegroundWindow(handle);
                }
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
            return false;
        }

        public static bool IsGameRunning(GameProfile profile, out Process activeProcess)
        {
            activeProcess = null;
            if (profile == null || profile.ProcessNames == null) return false;

            foreach (string procName in profile.ProcessNames)
            {
                if (string.IsNullOrWhiteSpace(procName)) continue;
                try
                {
                    Process[] procs = Process.GetProcessesByName(procName);
                    if (procs != null && procs.Length > 0)
                    {
                        int chosenIndex = 0;
                        for (int i = 0; i < procs.Length; i++)
                        {
                            try
                            {
                                if (procs[i].MainWindowHandle != IntPtr.Zero)
                                {
                                    chosenIndex = i;
                                    break;
                                }
                            }
                            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                        }

                        activeProcess = procs[chosenIndex];
                        for (int i = 0; i < procs.Length; i++)
                        {
                            if (i == chosenIndex) continue;
                            try { procs[i].Dispose(); } catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                        }
                        return true;
                    }
                }
                catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
            }
            return false;
        }

        public static string FindGameShortcut(params string[] patterns)
        {
            return StandaloneGameDetector.FindShortcut(patterns);
        }

        public static bool IsSteamClientInstalled()
        {
            return SteamGameDetector.IsSteamClientInstalled();
        }

        public static string ResolveExecutablePath(string detectedPath)
        {
            return IconExtractor.ResolveExecutablePath(detectedPath);
        }

        public static void ClearIconCache()
        {
            IconExtractor.ClearCache();
        }

        public static ImageSource ExtractGameIcon(string targetPath)
        {
            return IconExtractor.Extract(targetPath);
        }

        public static void ScanAllLocalInstalledGames(IEnumerable<GameProfile> profiles)
        {
            ScanAllLocalInstalledGames(profiles, false);
        }

        public static void ScanAllLocalInstalledGames(IEnumerable<GameProfile> profiles, bool forceRefresh)
        {
            if (profiles == null) return;

            if (forceRefresh)
            {
                InvalidateScanCache();
            }

            DateTime now = DateTime.UtcNow;
            var uncached = new List<GameProfile>();

            foreach (var profile in profiles)
            {
                if (profile == null) continue;
                string cacheKey = !string.IsNullOrEmpty(profile.Id) ? profile.Id : (profile.Name ?? "");
                CachedScanEntry cached = null;

                if (!forceRefresh && !string.IsNullOrEmpty(cacheKey))
                {
                    lock (_scanCacheLock)
                    {
                        CachedScanEntry entry;
                        if (_scanCache.TryGetValue(cacheKey, out entry) &&
                            (now - entry.ScannedUtc).TotalSeconds < ScanCacheTtlSeconds)
                        {
                            cached = entry;
                        }
                    }
                }

                if (cached != null)
                {
                    ApplyScanResult(profile, cached.IsInstalled, cached.DetectedPath);
                }
                else
                {
                    uncached.Add(profile);
                }
            }

            if (uncached.Count == 0) return;

            if (uncached.Count == 1)
            {
                StandaloneGameDetector.WarmShortcutCache();
                ScanSingleProfileUncached(uncached[0], now);
            }
            else
            {
                // Pre-warm independent shortcut, Steam library, and Riot caches concurrently
                Parallel.Invoke(
                    StandaloneGameDetector.WarmShortcutCache,
                    SteamGameDetector.WarmCache,
                    RiotGameDetector.WarmCache);

                var opts = new ParallelOptions { MaxDegreeOfParallelism = Math.Min(8, Math.Max(2, Environment.ProcessorCount)) };
                Parallel.ForEach(uncached, opts, delegate(GameProfile profile)
                {
                    ScanSingleProfileUncached(profile, now);
                });
            }
        }

        private static void ScanSingleProfileUncached(GameProfile profile, DateTime now)
        {
            try
            {
                string cacheKey = !string.IsNullOrEmpty(profile.Id) ? profile.Id : (profile.Name ?? "");
                string detectedPath;
                bool installed = IsGameInstalled(profile, out detectedPath);
                string resolvedPath = null;
                if (installed && !string.IsNullOrEmpty(detectedPath))
                {
                    string resolved = ResolveExecutablePath(detectedPath);
                    resolvedPath = !string.IsNullOrEmpty(resolved) ? resolved : detectedPath;
                }

                if (!string.IsNullOrEmpty(cacheKey))
                {
                    lock (_scanCacheLock)
                    {
                        _scanCache[cacheKey] = new CachedScanEntry
                        {
                            IsInstalled = installed,
                            DetectedPath = resolvedPath,
                            ScannedUtc = now
                        };
                    }
                }

                ApplyScanResult(profile, installed, resolvedPath);
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
        }

        private static void ApplyScanResult(GameProfile profile, bool installed, string resolvedPath)
        {
            profile.IsInstalled = installed;
            if (installed && !string.IsNullOrEmpty(resolvedPath))
            {
                profile.DetectedExecutablePath = resolvedPath;
                if (profile.IconImage == null)
                {
                    profile.IconImage = ExtractGameIcon(resolvedPath);
                }
            }
            else if (!profile.IsCustom)
            {
                profile.DetectedExecutablePath = null;
            }
        }

        public static bool IsGameInstalled(GameProfile profile, out string detectedPath)
        {
            detectedPath = null;
            if (profile == null) return false;

            string id = (profile.Id ?? "").ToLowerInvariant();

            if (id.Contains("bluestacks")) return BlueStacksDetector.DetectBlueStacks(out detectedPath);
            if (id.Equals("valo", StringComparison.OrdinalIgnoreCase)) return RiotGameDetector.DetectValorant(out detectedPath);
            if (id.Equals("lol", StringComparison.OrdinalIgnoreCase)) return RiotGameDetector.DetectLeague(out detectedPath);
            if (id.Equals("roblox", StringComparison.OrdinalIgnoreCase)) return StandaloneGameDetector.DetectRoblox(out detectedPath);
            if (id.Equals("tekken7", StringComparison.OrdinalIgnoreCase) || id.Equals("tekken8", StringComparison.OrdinalIgnoreCase))
                return StandaloneGameDetector.DetectTekken(id, out detectedPath);
            if (id.Equals("bloodborne", StringComparison.OrdinalIgnoreCase)) return StandaloneGameDetector.DetectBloodborne(out detectedPath);
            if (id.Equals("acu", StringComparison.OrdinalIgnoreCase)) return StandaloneGameDetector.DetectAssassinCreedUnity(out detectedPath);
            if (id.Equals("ac4bf", StringComparison.OrdinalIgnoreCase)) return StandaloneGameDetector.DetectAssassinCreedBlackFlag(out detectedPath);
            if (id.Equals("magicchess", StringComparison.OrdinalIgnoreCase)) return StandaloneGameDetector.DetectMagicChess(out detectedPath);

            int steamAppId = 0;
            if (id.Equals("cs2", StringComparison.OrdinalIgnoreCase)) steamAppId = 730;
            else if (id.Equals("apex", StringComparison.OrdinalIgnoreCase)) steamAppId = 1172470;
            else if (id.Equals("dota2", StringComparison.OrdinalIgnoreCase)) steamAppId = 570;

            if (steamAppId > 0)
            {
                string sc = FindGameShortcut(profile.Name, id);
                if (!string.IsNullOrEmpty(sc))
                {
                    detectedPath = sc;
                    return true;
                }

                if (SteamGameDetector.DetectSteamGame(steamAppId, out detectedPath)) return true;

                if (steamAppId == 1172470)
                {
                    string eaApex = @"C:\Program Files\EA Games\Apex\r5apex.exe";
                    if (File.Exists(eaApex))
                    {
                        detectedPath = eaApex;
                        return true;
                    }
                }

                return false;
            }

            if (id.Equals("fortnite", StringComparison.OrdinalIgnoreCase)) return StandaloneGameDetector.DetectFortnite(out detectedPath);
            if (id.Equals("genshin", StringComparison.OrdinalIgnoreCase)) return StandaloneGameDetector.DetectGenshin(out detectedPath);
            if (id.Equals("wuwa", StringComparison.OrdinalIgnoreCase)) return StandaloneGameDetector.DetectWutheringWaves(out detectedPath);
            if (id.Equals("minecraft", StringComparison.OrdinalIgnoreCase)) return StandaloneGameDetector.DetectMinecraft(out detectedPath);
            if (profile.IsCustom) return StandaloneGameDetector.DetectCustomGame(profile, out detectedPath);

            return false;
        }

        public static bool TryLaunchGame(GameProfile profile, out string statusMessage)
        {
            statusMessage = "";
            if (profile == null)
            {
                statusMessage = "Profile is null.";
                return false;
            }

            Process runningProc;
            if (IsGameRunning(profile, out runningProc))
            {
                BringWindowToForeground(runningProc);
                statusMessage = string.Format("{0} is already active. Focused window and engaged 0.500ms low-latency mode.", profile.Name);
                try { runningProc.Dispose(); } catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                return true;
            }

            string detectedPath;
            bool isInstalled = IsGameInstalled(profile, out detectedPath);
            if (!isInstalled)
            {
                statusMessage = string.Format("Pre-armed 0.500ms timer and High Performance mode, but {0} is not installed on this PC.", profile.Name);
                return false;
            }

            return GameProcessLauncher.LaunchGameProcess(profile, detectedPath, out statusMessage);
        }
    }
}
