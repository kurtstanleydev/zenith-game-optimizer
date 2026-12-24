using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using ZenithOptimizer.Models;

namespace ZenithOptimizer.Services
{
    public partial class ProcessMonitorService
    {
        private readonly object _stateLock = new object();
        private volatile bool _isManualBoostActive = false;
        private volatile bool _loggedSessionConflict = false;

        public bool IsManualBoostActive { get { return _isManualBoostActive; } }

        private void LogPerformanceConflictsOnce(GameProfile profile)
        {
            if (_loggedSessionConflict || profile == null) return;
            bool isEmu = string.Equals(profile.Id, "bluestacks", StringComparison.OrdinalIgnoreCase);
            string warning = _systemTweaks.GetPerformanceConflictSummary(isEmu);
            if (string.IsNullOrEmpty(warning)) return;
            _loggedSessionConflict = true;
            EmitLog(warning);
        }

        private void ReleaseActiveProcessLocked()
        {
            if (_activeProcess != null)
            {
                try { _activeProcess.Dispose(); }
                catch (Exception ex) { Debug.WriteLine("[ProcessMonitor.Opt] Dispose: " + ex.Message); }
                _activeProcess = null;
            }
            if (_activeProcessId > 0) { _priorityEngine.CleanupProcessState(_activeProcessId); _activeProcessId = 0; }
        }

        private void EngageActiveSubsystems(int activePid, bool runAutoPurge = true)
        {
            // Fast path: 0.500ms kernel timer synchronously (<0.2ms)
            if (_settings.EnableHighPrecisionTimer) _timerEngine.EnableHighResolution();

            // I/O & registry subsystems asynchronously so game-launch engagement is non-blocking
            Task.Run(() =>
            {
                try
                {
                    string mmcssMsg;
                    if (_settings.EnablePowerPlanSwitching) _powerService.SetHighPerformanceScheme();
                    if (_settings.EnableAudioStabilization) _systemTweaks.StabilizeAudioEngine();
                    if (_settings.EnableGpuPriority) _systemTweaks.SetMmcssGamingPriority(true, out mmcssMsg);
                    if (runAutoPurge && _settings.EnableAutoStandbyPurge)
                        _memoryService.PurgeSafeBackgroundMemory(activePid > 0 ? (uint)activePid : 0u);
                }
                catch (Exception ex) { Debug.WriteLine("[ProcessMonitor.Opt] Async subsystems: " + ex.Message); }
            });
        }

        private void HandleGameStarted(GameProfile profile, Process process)
        {
            if (profile == null || process == null) return;
            int pid = 0;
            try { pid = process.Id; } catch (Exception ex) { Debug.WriteLine("[ProcessMonitor.Opt] PID: " + ex.Message); }

            string preArmedId;
            lock (_stateLock)
            {
                if (_activeProfile != null && _activeProfile != profile) _activeProfile.IsActive = false;
                if (_activeProcess != null && !ReferenceEquals(_activeProcess, process)) ReleaseActiveProcessLocked();
                _activeProfile = profile;
                _activeProcess = process;
                _activeProcessId = pid;
                _preArmedSinceUtc = DateTime.MinValue;
                profile.IsActive = true;
                _cachedPowerPlan = null;
                preArmedId = _preArmedOptimizedProfileId;
                _preArmedOptimizedProfileId = null;
            }

            // 1. Instant critical-path boost (<0.5ms): 0.5ms timer + High Priority + EcoQoS OFF + MemoryPriority NORMAL
            if (_settings.EnableHighPrecisionTimer) _timerEngine.EnableHighResolution();
            _priorityEngine.OptimizeGameProcess(process, _settings.EnablePCoreAffinity && profile.EnablePCoreAffinity, _settings.EnableHighPriority && profile.EnableHighPriority);
            EngageActiveSubsystems(pid);

            string procName = "";
            try { procName = process.ProcessName ?? ""; } catch (Exception ex) { Debug.WriteLine("[ProcessMonitor.Opt] Name: " + ex.Message); }

            // 2. Non-blocking game-specific zero-drawback tuners + GPU routing + background throttle
            Task.Run(() =>
            {
                try
                {
                    LogPerformanceConflictsOnce(profile);
                    if (_settings.EnableBackgroundThrottling) _priorityEngine.ThrottleBackgroundApps(true);

                    if (!string.IsNullOrEmpty(profile.DetectedExecutablePath) &&
                        profile.DetectedExecutablePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) &&
                        File.Exists(profile.DetectedExecutablePath))
                    {
                        string gpuMsg;
                        _gameTuner.ForceDedicatedGpuForGame(profile.DetectedExecutablePath, out gpuMsg);
                    }

                    string tunerMsg;
                    if (profile.Id == "roblox" || procName.IndexOf("RobloxPlayer", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        _gameTuner.Roblox.ApplyRobloxZeroDrawbackPerformanceSuite(out tunerMsg);
                        _gameTuner.Roblox.ElevateRobloxCpuPriority(out tunerMsg);
                        _gameTuner.Roblox.EnforceDiscreteGpuForRoblox(out tunerMsg);
                        _gameTuner.Roblox.DisableRobloxPowerThrottling(out tunerMsg);
                        EmitLog("Roblox Zero-Drawback Performance Suite engaged.");
                    }
                    else if ((profile.Id == "bluestacks" || procName.IndexOf("HD-Player", StringComparison.OrdinalIgnoreCase) >= 0) && preArmedId != profile.Id)
                    {
                        _blueStacksOptimizer.OptimizeForMobileLegends(out tunerMsg);
                        EmitLog("BlueStacks / MLBB Zero-Drawback Suite engaged: " + tunerMsg);
                    }
                    else if (profile.Id == "wuwa")
                    {
                        _gameTuner.WutheringWaves.EnforceDiscreteGpuForWuWa(out tunerMsg);
                        _gameTuner.WutheringWaves.DisableWuWaFullscreenOptimizations(out tunerMsg);
                        EmitLog("Wuthering Waves ACE-safe GPU & DirectFlip applied.");
                    }
                }
                catch (Exception ex) { Debug.WriteLine("[ProcessMonitor.Opt] Game tuner async: " + ex.Message); }
            });

            EmitLog(string.Format("Optimization engaged: {0} (PID {1}). 0.5ms Timer + Priority active.", profile.Name, pid));
            var startedHandler = GameStarted;
            if (startedHandler != null) startedHandler(profile);
        }

        private void HandleGameExited(GameProfile profile)
        {
            GameProfile exitedProfile = profile;
            lock (_stateLock)
            {
                if (exitedProfile == null) exitedProfile = _activeProfile;
                if (exitedProfile != null) exitedProfile.IsActive = false;
                ReleaseActiveProcessLocked();
                _activeProfile = null;
                _preArmedSinceUtc = DateTime.MinValue;
                _preArmedOptimizedProfileId = null;
                _isManualBoostActive = false;
                _loggedSessionConflict = false;
                _cachedPowerPlan = null;
                _lastFgPid = 0;
                _idleScanTick = 0;
            }

            if (exitedProfile != null)
            {
                string mmcssMsg;
                if (_settings.EnablePowerPlanSwitching) _powerService.RestoreOriginalScheme();
                if (_settings.EnableBackgroundThrottling) _priorityEngine.ThrottleBackgroundApps(false);
                if (_settings.EnableGpuPriority) _systemTweaks.SetMmcssGamingPriority(false, out mmcssMsg);
                _timerEngine.RestoreResolution();

                EmitLog(string.Format("Game exited: {0}. Standard system state restored.", exitedProfile.Name));
                var exitedHandler = GameExited;
                if (exitedHandler != null) exitedHandler(exitedProfile);
            }
            _memoryService.TrimSelfMemory();
        }

        public bool ForceOptimizeGame(GameProfile profile, bool autoLaunch, out string statusMessage)
        {
            statusMessage = "";
            if (profile == null) return false;

            Task.Run(() =>
            {
                string dnsMsg;
                _gameTuner.FlushDnsForOnlineMatch(out dnsMsg);
                if (!string.IsNullOrEmpty(profile.DetectedExecutablePath) && profile.DetectedExecutablePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(profile.DetectedExecutablePath))
                {
                    string gpuMsg;
                    _gameTuner.ForceDedicatedGpuForGame(profile.DetectedExecutablePath, out gpuMsg);
                }
            });

            Process targetProcess;
            if (GameLauncherService.IsGameRunning(profile, out targetProcess))
            {
                HandleGameStarted(profile, targetProcess);
                try { GameLauncherService.BringWindowToForeground(targetProcess); }
                catch (Exception ex) { Debug.WriteLine("[ProcessMonitor.Opt] Focus: " + ex.Message); }
                statusMessage = string.Format("{0} is active. Window focused and 0.500ms timer locked.", profile.Name);
                EmitLog(statusMessage);
                return true;
            }

            lock (_stateLock)
            {
                if (_activeProfile != null && _activeProfile != profile) _activeProfile.IsActive = false;
                ReleaseActiveProcessLocked();
                _activeProfile = profile;
                profile.IsActive = true;
                _preArmedSinceUtc = DateTime.UtcNow;
                _preArmedOptimizedProfileId = null;
                _cachedPowerPlan = null;
            }

            EngageActiveSubsystems(0);
            LogPerformanceConflictsOnce(profile);

            if (profile.Id == "bluestacks" || (profile.PrimaryProcessName != null && profile.PrimaryProcessName.IndexOf("HD-Player", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                string bsMsg;
                _blueStacksOptimizer.OptimizeForMobileLegends(out bsMsg);
                lock (_stateLock) { _preArmedOptimizedProfileId = profile.Id; }
                EmitLog(bsMsg);
            }

            if (autoLaunch)
            {
                string launchMsg;
                if (GameLauncherService.TryLaunchGame(profile, out launchMsg))
                {
                    statusMessage = string.Format("Pre-armed and launching {0} (0.500ms Timer, High GPU, Audio Shield).", profile.Name);
                    EmitLog(statusMessage);
                    EmitLog(launchMsg);
                    return true;
                }
                HandleGameExited(profile);
                statusMessage = string.Format("{0} could not be launched ({1}).", profile.Name, launchMsg);
                EmitLog(launchMsg);
                return false;
            }

            statusMessage = string.Format("Pre-armed low-latency timer for {0}. Ready for launch.", profile.Name);
            EmitLog(statusMessage);
            return true;
        }

        public void ForceOptimizeGame(GameProfile profile) { string m; ForceOptimizeGame(profile, true, out m); }

        public bool EngageManualBoost(out long freedBytes, out string statusMessage)
        {
            EngageActiveSubsystems(0, false);
            freedBytes = _memoryService.PurgeSafeBackgroundMemory();
            lock (_stateLock) { _isManualBoostActive = true; _cachedPowerPlan = null; }

            double mb = Math.Round((double)freedBytes / (1024 * 1024), 1);
            statusMessage = mb > 0
                ? string.Format("Manual boost active: 0.500ms timer, High Performance power, Audio Shield ({0:0.0} MB RAM trimmed).", mb)
                : "Manual boost active: 0.500ms timer, High Performance power, Audio Shield.";
            EmitLog(statusMessage);
            return true;
        }

        public bool DisengageManualBoost(out string statusMessage)
        {
            bool hasActiveGame;
            lock (_stateLock)
            {
                _isManualBoostActive = false;
                hasActiveGame = (_activeProfile != null && _activeProcess != null);
                _cachedPowerPlan = null;
            }

            if (!hasActiveGame)
            {
                string mmcssMsg;
                _timerEngine.RestoreResolution();
                _powerService.RestoreOriginalScheme();
                _priorityEngine.ThrottleBackgroundApps(false);
                if (_settings.EnableGpuPriority) _systemTweaks.SetMmcssGamingPriority(false, out mmcssMsg);
                _memoryService.TrimSelfMemory();
                statusMessage = "Manual boost disengaged. Standard timer and power scheme restored.";
            }
            else statusMessage = "Manual boost flag cleared (active game optimization remains engaged).";

            EmitLog(statusMessage);
            return true;
        }

        public void RestoreToIdle()
        {
            GameProfile preArmed = null;
            lock (_stateLock)
            {
                _isManualBoostActive = false;
                if (_activeProfile != null && _activeProcess == null) preArmed = _activeProfile;
                _cachedPowerPlan = null;
            }
            if (preArmed != null) { HandleGameExited(preArmed); return; }
            string msg; DisengageManualBoost(out msg);
        }

        public int LoadSavedCustomProfiles()
        {
            if (_settings == null) return 0;
            lock (_stateLock)
            {
                int loaded = _settings.LoadCustomProfilesInto(_profiles);
                System.Threading.Interlocked.Increment(ref _profilesVersion);
                return loaded;
            }
        }

        public GameProfile AddAndPersistCustomProfile(string name, string processName, string category, string executablePath = null)
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(processName)) return null;
            GameProfile profile;
            lock (_stateLock)
            {
                profile = _settings.AddOrUpdateCustomProfile(_profiles, name, processName, category, executablePath);
                System.Threading.Interlocked.Increment(ref _profilesVersion);
            }
            if (!string.IsNullOrEmpty(executablePath) && File.Exists(executablePath))
            {
                try { profile.IconImage = GameLauncherService.ExtractGameIcon(executablePath); }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
            }
            _settings.Save();
            GameLauncherService.InvalidateScanCache();
            EmitLog("Added custom profile: " + profile.Name + " (" + profile.PrimaryProcessName + ".exe)");
            return profile;
        }

        public bool RemoveCustomProfile(string profileId)
        {
            if (string.IsNullOrEmpty(profileId)) return false;
            GameProfile target;
            bool wasActive;
            lock (_stateLock)
            {
                target = _profiles.Find(p => p != null && p.IsCustom && string.Equals(p.Id, profileId, StringComparison.OrdinalIgnoreCase));
                if (target == null) return false;
                wasActive = ReferenceEquals(_activeProfile, target);
            }
            if (wasActive) HandleGameExited(target);
            lock (_stateLock)
            {
                _profiles.Remove(target);
                _settings.RemoveCustomGameReferences(target.Id);
                System.Threading.Interlocked.Increment(ref _profilesVersion);
            }
            _settings.Save();
            GameLauncherService.InvalidateScanCache();
            EmitLog("Removed custom profile: " + target.Name);
            return true;
        }

        public void RestoreAllDefaults()
        {
            try
            {
                lock (_stateLock)
                {
                    if (_activeProfile != null) { _activeProfile.IsActive = false; _activeProfile = null; }
                    ReleaseActiveProcessLocked();
                    _preArmedSinceUtc = DateTime.MinValue;
                    _preArmedOptimizedProfileId = null;
                    _isManualBoostActive = false;
                    _loggedSessionConflict = false;
                    _cachedPowerPlan = null;
                }
                _timerEngine.RestoreResolution();
                _powerService.RestoreOriginalScheme();
                _priorityEngine.ThrottleBackgroundApps(false);

                string netMsg, dvrMsg, mmcssMsg, coolerMsg;
                _networkOptimizer.RestoreDefaultNetworkSettings(out netMsg);
                _systemTweaks.SetGameDvrDisabled(false, out dvrMsg);
                _systemTweaks.SetMmcssGamingPriority(false, out mmcssMsg);
                _settings.DisableGameDVR = false;
                if (_settings.EnableLaptopThermalGuard || _powerService.IsLaptopThermalGuardActive())
                    _powerService.RestoreLaptopThermalGuard(out coolerMsg);
                _settings.EnableLaptopThermalGuard = false;
                _settings.Save();
                EmitLog("All settings reverted to standard Windows defaults.");
            }
            catch (Exception ex) { EmitLog("Error during default restoration: " + ex.Message); }
        }

        private void EmitLog(string msg) { var h = LogMessage; if (h != null) h(msg); }
    }
}
