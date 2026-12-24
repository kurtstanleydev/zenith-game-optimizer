using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Web.Script.Serialization;
using ZenithOptimizer.Services.Tuners;

namespace ZenithOptimizer.Models
{
    public class CustomGameEntry
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public string ProcessName { get; set; }
        public string ExecutablePath { get; set; }

        public GameProfile ToGameProfile()
        {
            string cleanName = (Name ?? "").Trim();
            string cleanProc = (ProcessName ?? "").Replace(".exe", "").Trim();
            var profile = new GameProfile
            {
                Id = string.IsNullOrEmpty(Id) ? ("custom_" + Guid.NewGuid().ToString("N").Substring(0, 8)) : Id,
                Name = cleanName,
                Category = string.IsNullOrWhiteSpace(Category) ? "Custom Game" : Category.Trim(),
                Description = "Custom profile for " + cleanName + ". Auto-allocates high priority and 0.500ms timer.",
                OptimizationBadge = "Custom Optimized",
                TargetPacing = "High Precision",
                IsCustom = true,
                IsInstalled = string.IsNullOrEmpty(ExecutablePath) || File.Exists(ExecutablePath),
                DetectedExecutablePath = ExecutablePath
            };
            if (!string.IsNullOrEmpty(cleanProc)) profile.ProcessNames.Add(cleanProc);
            return profile;
        }
    }

    public class OptimizationSettings
    {
        public bool AutoOptimizeOnGameLaunch { get; set; }
        public bool EnableHighPrecisionTimer { get; set; }
        public bool EnablePCoreAffinity { get; set; }
        public bool EnableHighPriority { get; set; }
        public bool EnableBackgroundThrottling { get; set; }
        public bool EnableAutoStandbyPurge { get; set; }
        public bool EnablePowerPlanSwitching { get; set; }
        public bool EnableNetworkOptimization { get; set; }
        public bool DisableGameDVR { get; set; }
        public bool EnableAudioStabilization { get; set; }
        public bool EnableGpuPriority { get; set; }
        public bool EnableWindowsGameMode { get; set; }
        public bool MinimizeToSystemTray { get; set; }
        public bool EnableLaptopThermalGuard { get; set; }
        public string Theme { get; set; }
        public Dictionary<string, bool> ToolActiveStates { get; set; }

        public string GameViewMode { get; set; }
        public string GameSortMode { get; set; }
        public List<string> FavoriteGameIds { get; set; }
        public List<string> CustomGameOrder { get; set; }
        public List<CustomGameEntry> SavedCustomGames { get; set; }

        public int SniperSensorX { get; set; }
        public int SniperSensorY { get; set; }
        public bool SniperHasClickTarget { get; set; }
        public int SniperClickX { get; set; }
        public int SniperClickY { get; set; }
        public bool SniperUseCalibratedColor { get; set; }
        public int SniperTargetColorR { get; set; }
        public int SniperTargetColorG { get; set; }
        public int SniperTargetColorB { get; set; }
        public int SniperColorTolerance { get; set; }
        public string SniperTriggerMode { get; set; }
        public int SniperSamplingRadius { get; set; }
        public string SniperColorPreset { get; set; }
        public bool SniperDynamicTrackingEnabled { get; set; }
        public int SniperTrackCorridorWidth { get; set; }
        public int SniperTrackCorridorHeight { get; set; }
        public int SniperTrackScanStep { get; set; }
        public string SniperCaptureMethod { get; set; }
        public string SniperClickMode { get; set; }
        public int SniperAuctionCountdownSeconds { get; set; }
        public string SniperClickTargetMode { get; set; }
        public bool SniperRestoreCursor { get; set; }

        public bool IsFpsMeterEnabled { get; set; }
        public int FpsMeterX { get; set; }
        public int FpsMeterY { get; set; }
        public bool SniperIsCompactMode { get; set; }
        public bool SniperMarkersHidden { get; set; }

        private static readonly object _saveLock = new object();

        public OptimizationSettings()
        {
            AutoOptimizeOnGameLaunch = true; EnableHighPrecisionTimer = true; EnableHighPriority = true;
            EnablePowerPlanSwitching = true; DisableGameDVR = true; EnableAudioStabilization = true;
            EnableWindowsGameMode = true; MinimizeToSystemTray = true;
            Theme = "Dark"; GameViewMode = "Cards"; GameSortMode = "Installed";
            ToolActiveStates = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            FavoriteGameIds = new List<string>(); CustomGameOrder = new List<string>(); SavedCustomGames = new List<CustomGameEntry>();
            SniperTargetColorR = 46; SniperTargetColorG = 204; SniperTargetColorB = 113; SniperColorTolerance = 45;
            SniperTriggerMode = "Edge"; SniperSamplingRadius = 4; SniperColorPreset = "Green";
            SniperDynamicTrackingEnabled = true; SniperTrackCorridorWidth = 260; SniperTrackCorridorHeight = 32;
            SniperTrackScanStep = 4; SniperCaptureMethod = "Auto"; SniperClickMode = "Dual";
            SniperAuctionCountdownSeconds = 5; SniperClickTargetMode = "FixedTarget";
            FpsMeterX = -1; FpsMeterY = -1; SniperMarkersHidden = true;
        }

        public static string GetSettingsFilePath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"ZenithOptimizer\settings.json");
        }

        public static OptimizationSettings Load()
        {
            try
            {
                string file = GetSettingsFilePath(), tempFile = file + ".tmp";
                string target = File.Exists(file) ? file : (File.Exists(tempFile) ? tempFile : null);
                if (target != null)
                {
                    var loaded = new JavaScriptSerializer().Deserialize<OptimizationSettings>(File.ReadAllText(target));
                    if (loaded != null)
                    {
                        if (loaded.ToolActiveStates == null) loaded.ToolActiveStates = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
                        if (loaded.FavoriteGameIds == null) loaded.FavoriteGameIds = new List<string>();
                        if (loaded.CustomGameOrder == null) loaded.CustomGameOrder = new List<string>();
                        if (loaded.SavedCustomGames == null) loaded.SavedCustomGames = new List<CustomGameEntry>();
                        if (string.IsNullOrEmpty(loaded.GameViewMode)) loaded.GameViewMode = "Cards";
                        if (string.IsNullOrEmpty(loaded.GameSortMode)) loaded.GameSortMode = "Installed";
                        if (string.IsNullOrEmpty(loaded.SniperColorPreset)) loaded.SniperColorPreset = "Green";
                        if (loaded.SniperTrackCorridorWidth <= 0) loaded.SniperTrackCorridorWidth = 260;
                        if (loaded.SniperTrackCorridorHeight <= 0) loaded.SniperTrackCorridorHeight = 32;
                        if (loaded.SniperTrackScanStep <= 0) loaded.SniperTrackScanStep = 4;
                        if (string.IsNullOrEmpty(loaded.SniperCaptureMethod)) loaded.SniperCaptureMethod = "Auto";
                        if (string.IsNullOrEmpty(loaded.SniperClickMode)) loaded.SniperClickMode = "Dual";
                        if (loaded.SniperAuctionCountdownSeconds <= 0) loaded.SniperAuctionCountdownSeconds = 5;
                        if (string.IsNullOrEmpty(loaded.SniperClickTargetMode)) loaded.SniperClickTargetMode = "FixedTarget";
                        if (target == tempFile && !File.Exists(file))
                            try { File.Move(tempFile, file); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                        return loaded;
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return new OptimizationSettings();
        }

        public int LoadCustomProfilesInto(List<GameProfile> profiles)
        {
            if (profiles == null || SavedCustomGames == null || SavedCustomGames.Count == 0) return 0;
            int added = 0;
            foreach (var entry in SavedCustomGames)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(entry.ProcessName)) continue;
                string cleanProc = entry.ProcessName.Replace(".exe", "").Trim();
                if (profiles.Exists(p => p != null && (string.Equals(p.Id, entry.Id, StringComparison.OrdinalIgnoreCase) || (p.IsCustom && string.Equals(p.PrimaryProcessName, cleanProc, StringComparison.OrdinalIgnoreCase)))))
                    continue;
                profiles.Add(entry.ToGameProfile());
                added++;
            }
            return added;
        }

        public GameProfile AddOrUpdateCustomProfile(List<GameProfile> profiles, string name, string processName, string category, string executablePath)
        {
            string cleanName = name.Trim(), cleanProc = processName.Replace(".exe", "").Trim();
            string cleanCat = string.IsNullOrWhiteSpace(category) ? "Custom Game" : category.Trim();
            GameProfile profile = profiles.Find(p => p != null && p.IsCustom && string.Equals(p.PrimaryProcessName, cleanProc, StringComparison.OrdinalIgnoreCase));
            if (profile != null)
            {
                profile.Name = cleanName; profile.Category = cleanCat; profile.IsInstalled = true;
                if (!string.IsNullOrEmpty(executablePath)) profile.DetectedExecutablePath = executablePath;
            }
            else
            {
                profile = new CustomGameEntry { Id = "custom_" + Guid.NewGuid().ToString("N").Substring(0, 8), Name = cleanName, Category = cleanCat, ProcessName = cleanProc, ExecutablePath = executablePath }.ToGameProfile();
                profile.IsInstalled = true;
                profiles.Add(profile);
            }
            UpsertCustomGame(profile, cleanProc);
            return profile;
        }

        public void UpsertCustomGame(GameProfile profile, string cleanProc)
        {
            if (profile == null) return;
            if (SavedCustomGames == null) SavedCustomGames = new List<CustomGameEntry>();
            SavedCustomGames.RemoveAll(c => c == null || string.Equals(c.Id, profile.Id, StringComparison.OrdinalIgnoreCase) || string.Equals(c.ProcessName, cleanProc, StringComparison.OrdinalIgnoreCase));
            SavedCustomGames.Add(new CustomGameEntry { Id = profile.Id, Name = profile.Name, Category = profile.Category, ProcessName = cleanProc, ExecutablePath = profile.DetectedExecutablePath });
        }

        public void RemoveCustomGameReferences(string profileId)
        {
            if (string.IsNullOrEmpty(profileId)) return;
            if (SavedCustomGames != null) SavedCustomGames.RemoveAll(c => c == null || string.Equals(c.Id, profileId, StringComparison.OrdinalIgnoreCase));
            if (FavoriteGameIds != null) FavoriteGameIds.RemoveAll(id => string.Equals(id, profileId, StringComparison.OrdinalIgnoreCase));
            if (CustomGameOrder != null) CustomGameOrder.RemoveAll(id => string.Equals(id, profileId, StringComparison.OrdinalIgnoreCase));
        }

        public bool Save()
        {
            lock (_saveLock)
            {
                try
                {
                    TunerHelper.WriteFileAtomic(GetSettingsFilePath(), new JavaScriptSerializer().Serialize(this));
                    return true;
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
            }
        }
    }
}
