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
        private class CachedScanEntry { public bool IsInstalled; public string DetectedPath; public DateTime ScannedUtc; }

        private const double ScanCacheTtlSeconds = 30.0;
        private const int SW_RESTORE = 9;
        private static readonly object _scanCacheLock = new object();
        private static readonly Dictionary<string, CachedScanEntry> _scanCache = new Dictionary<string, CachedScanEntry>(StringComparer.OrdinalIgnoreCase);

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        public static void InvalidateScanCache()
        {
            lock (_scanCacheLock) _scanCache.Clear();
            StandaloneGameDetector.InvalidateCache(); SteamGameDetector.InvalidateCache(); RiotGameDetector.InvalidateCache();
        }

        public static bool BringWindowToForeground(Process process)
        {
            if (process == null) return false;
            try { IntPtr h = process.MainWindowHandle; if (h != IntPtr.Zero) { ShowWindow(h, SW_RESTORE); return SetForegroundWindow(h); } }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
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
                    if (procs == null || procs.Length == 0) continue;
                    int chosen = 0;
                    for (int i = 0; i < procs.Length; i++)
                    {
                        try { if (procs[i].MainWindowHandle != IntPtr.Zero) { chosen = i; break; } }
                        catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    }
                    activeProcess = procs[chosen];
                    for (int i = 0; i < procs.Length; i++) if (i != chosen) try { procs[i].Dispose(); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    return true;
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
            }
            return false;
        }

        public static string FindGameShortcut(params string[] patterns) { return StandaloneGameDetector.FindShortcut(patterns); }
        public static bool IsSteamClientInstalled() { return SteamGameDetector.IsSteamClientInstalled(); }
        public static string ResolveExecutablePath(string detectedPath) { return IconExtractor.ResolveExecutablePath(detectedPath); }
        public static void ClearIconCache() { IconExtractor.ClearCache(); }
        public static ImageSource ExtractGameIcon(string targetPath) { return IconExtractor.Extract(targetPath); }
        public static void ScanAllLocalInstalledGames(IEnumerable<GameProfile> profiles) { ScanAllLocalInstalledGames(profiles, false); }

        public static void ScanAllLocalInstalledGames(IEnumerable<GameProfile> profiles, bool forceRefresh)
        {
            if (profiles == null) return;
            if (forceRefresh) InvalidateScanCache();

            DateTime now = DateTime.UtcNow;
            var uncached = new List<GameProfile>();
            foreach (var p in profiles)
            {
                if (p == null) continue;
                string key = !string.IsNullOrEmpty(p.Id) ? p.Id : (p.Name ?? "");
                CachedScanEntry cached = null;
                if (!forceRefresh && !string.IsNullOrEmpty(key))
                    lock (_scanCacheLock) { CachedScanEntry e; if (_scanCache.TryGetValue(key, out e) && (now - e.ScannedUtc).TotalSeconds < ScanCacheTtlSeconds) cached = e; }
                if (cached != null) ApplyScanResult(p, cached.IsInstalled, cached.DetectedPath);
                else uncached.Add(p);
            }
            if (uncached.Count == 0) return;

            if (uncached.Count == 1) { StandaloneGameDetector.WarmShortcutCache(); ScanSingleProfileUncached(uncached[0], now); return; }
            Parallel.Invoke(StandaloneGameDetector.WarmShortcutCache, SteamGameDetector.WarmCache, RiotGameDetector.WarmCache);
            Parallel.ForEach(uncached, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(8, Math.Max(2, Environment.ProcessorCount)) }, p => ScanSingleProfileUncached(p, now));
        }

        private static void ScanSingleProfileUncached(GameProfile profile, DateTime now)
        {
            try
            {
                string key = !string.IsNullOrEmpty(profile.Id) ? profile.Id : (profile.Name ?? ""), detectedPath;
                bool installed = IsGameInstalled(profile, out detectedPath);
                string resolved = (installed && !string.IsNullOrEmpty(detectedPath)) ? (ResolveExecutablePath(detectedPath) ?? detectedPath) : null;
                if (!string.IsNullOrEmpty(key)) lock (_scanCacheLock) _scanCache[key] = new CachedScanEntry { IsInstalled = installed, DetectedPath = resolved, ScannedUtc = now };
                ApplyScanResult(profile, installed, resolved);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private static void ApplyScanResult(GameProfile profile, bool installed, string resolvedPath)
        {
            profile.IsInstalled = installed;
            if (installed && !string.IsNullOrEmpty(resolvedPath))
            {
                profile.DetectedExecutablePath = resolvedPath;
                if (profile.IconImage == null) profile.IconImage = ExtractGameIcon(resolvedPath);
            }
            else if (!profile.IsCustom) profile.DetectedExecutablePath = null;
        }

        public static bool IsGameInstalled(GameProfile profile, out string detectedPath)
        {
            detectedPath = null;
            if (profile == null) return false;
            string id = (profile.Id ?? "").ToLowerInvariant();
            if (id.Contains("bluestacks")) return BlueStacksDetector.DetectBlueStacks(out detectedPath);
            switch (id)
            {
                case "valo": return RiotGameDetector.DetectValorant(out detectedPath);
                case "lol": return RiotGameDetector.DetectLeague(out detectedPath);
                case "roblox": return StandaloneGameDetector.DetectRoblox(out detectedPath);
                case "tekken7": case "tekken8": return StandaloneGameDetector.DetectTekken(id, out detectedPath);
                case "bloodborne": return StandaloneGameDetector.DetectBloodborne(out detectedPath);
                case "acu": return StandaloneGameDetector.DetectAssassinCreedUnity(out detectedPath);
                case "ac4bf": return StandaloneGameDetector.DetectAssassinCreedBlackFlag(out detectedPath);
                case "magicchess": return StandaloneGameDetector.DetectMagicChess(out detectedPath);
                case "fortnite": return StandaloneGameDetector.DetectFortnite(out detectedPath);
                case "genshin": return StandaloneGameDetector.DetectGenshin(out detectedPath);
                case "wuwa": return StandaloneGameDetector.DetectWutheringWaves(out detectedPath);
                case "minecraft": return StandaloneGameDetector.DetectMinecraft(out detectedPath);
                case "cs2": case "apex": case "dota2":
                    int appId = id == "cs2" ? 730 : (id == "apex" ? 1172470 : 570);
                    string sc = FindGameShortcut(profile.Name, id);
                    if (!string.IsNullOrEmpty(sc)) { detectedPath = sc; return true; }
                    if (SteamGameDetector.DetectSteamGame(appId, out detectedPath)) return true;
                    if (appId == 1172470 && File.Exists(@"C:\Program Files\EA Games\Apex\r5apex.exe")) { detectedPath = @"C:\Program Files\EA Games\Apex\r5apex.exe"; return true; }
                    return false;
                default: return profile.IsCustom && StandaloneGameDetector.DetectCustomGame(profile, out detectedPath);
            }
        }

        public static bool TryLaunchGame(GameProfile profile, out string statusMessage)
        {
            statusMessage = "";
            if (profile == null) { statusMessage = "Profile is null."; return false; }
            Process running;
            if (IsGameRunning(profile, out running))
            {
                BringWindowToForeground(running);
                statusMessage = string.Format("{0} is already active. Focused window and engaged 0.500ms low-latency mode.", profile.Name);
                try { running.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                return true;
            }
            string detectedPath;
            if (!IsGameInstalled(profile, out detectedPath))
            {
                statusMessage = string.Format("Pre-armed 0.500ms timer and High Performance mode, but {0} is not installed on this PC.", profile.Name);
                return false;
            }
            return GameProcessLauncher.LaunchGameProcess(profile, detectedPath, out statusMessage);
        }
    }
}
