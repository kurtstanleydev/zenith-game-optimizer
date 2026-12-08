using System;
using ZenithOptimizer.Services.Tuners;

namespace ZenithOptimizer.Services
{
    public partial class GameSpecificTunerService
    {
        public bool CheckHardwareVirtualization(out bool isEn, out string det) { return _blueStacks.CheckHardwareVirtualization(out isEn, out det); }
        public bool CheckVbsConflictStatus(out string det) { return _blueStacks.CheckVbsConflictStatus(out det); }
        public bool VerifyGuestMemoryShield(out string st) { return _blueStacks.VerifyGuestMemoryShield(out st); }
        public string AuditAndroidRootStatus() { return _blueStacks.AuditAndroidRootStatus(); }
        public string AuditFairPlayAntiBanSafety() { return _blueStacks.AuditFairPlayAntiBanSafety(); }
        public bool TuneBlueStacksRam(int r, out string m) { return _blueStacks.TuneBlueStacksRam(r, out m); }
        public bool AllocateDedicated8GbRam(out string m) { return _blueStacks.AllocateDedicated8GbRam(out m); }
        public bool EnableHighFpsMode(int fps, out string m) { return _blueStacks.EnableHighFpsMode(fps, out m); }
        public bool Unlock144HzHyperRefresh(out string m) { return _blueStacks.Unlock144HzHyperRefresh(out m); }
        public bool Set90FpsEsportsMode(out string m) { return _blueStacks.Set90FpsEsportsMode(out m); }
        public bool EnableAstcHardwareDecoding(out string m) { return _blueStacks.EnableAstcHardwareDecoding(out m); }
        public bool SetBlueStacksRenderer(string r, out string m) { return _blueStacks.SetBlueStacksRenderer(r, out m); }
        public bool EnforceBlueStacksDirectXBackend(out string m) { return _blueStacks.EnforceBlueStacksDirectXBackend(out m); }
        public bool SetDisplayResolutionPreset(int w, int h, out string m) { return _blueStacks.SetDisplayResolutionPreset(w, h, out m); }
        public bool SetUltraWideAspectRatio(int w, int h, out string m) { return _blueStacks.SetUltraWideAspectRatio(w, h, out m); }
        public bool EnforceUltraWide21By9Fov(out string m) { return _blueStacks.EnforceUltraWide21By9Fov(out m); }
        public bool LockBlueStacksWindowAspect16By9(out string m) { return _blueStacks.LockBlueStacksWindowAspect16By9(out m); }
        public bool ConfigureMicroAnalogDeadzone(out string m) { return _blueStacks.ConfigureMicroAnalogDeadzone(out m); }
        public bool SetBlueStacksJoystickDeadzone(int d, out string m) { return _blueStacks.SetBlueStacksJoystickDeadzone(d, out m); }
        public bool SetBlueStacksInputPollingRate(int hz, out string m) { return _blueStacks.SetBlueStacksInputPollingRate(hz, out m); }
        public bool ConfigureJoystickAutoRecenter(out string m) { return _blueStacks.ConfigureJoystickAutoRecenter(out m); }
        public bool ConfigureSkillCancelSwipeZone(out string m) { return _blueStacks.ConfigureSkillCancelSwipeZone(out m); }
        public bool ConfigureMicroAimingSniperSensitivity(out string m) { return _blueStacks.ConfigureMicroAimingSniperSensitivity(out m); }
        public bool TuneAdbFastInputDispatch(out string m) { return _blueStacks.TuneAdbFastInputDispatch(out m); }
        public bool LockMicrosecondTouchInputTimer(out string m) { return _blueStacks.LockMicrosecondTouchInputTimer(out m); }
        public bool ConfigureArm64DirectTranslation(out string m) { return _blueStacks.ConfigureArm64DirectTranslation(out m); }
        public bool DisableBlueStacksSidebarAds(out string m) { return _blueStacks.DisableBlueStacksSidebarAds(out m); }
        public bool ConfigureMlbbFastCastSmartKeys(out string m) { return _blueStacks.ConfigureMlbbFastCastSmartKeys(out m); }
        public bool SpoofRogPhone7Ultimate(out string m) { return _blueStacks.SpoofRogPhone7Ultimate(out m); }
        public bool SpoofBlackShark5Pro(out string m) { return _blueStacks.SpoofBlackShark5Pro(out m); }
        public bool SpoofSamsungS23UltraDeviceProfile(out string m) { return _blueStacks.SpoofSamsungS23UltraDeviceProfile(out m); }
        public bool ConfigureBstNetworkClamp(out string m) { return _blueStacks.ConfigureBstNetworkClamp(out m); }
        public bool PrioritizeMobaPacketsQoS(out string m) { return _blueStacks.PrioritizeMobaPacketsQoS(out m); }
        public bool OptimizeMlbbNetworkMtuBuffer(out string m) { return _blueStacks.OptimizeMlbbNetworkMtuBuffer(out m); }
        public bool FlushMlbSoutheastAsiaDns(out string m) { return _blueStacks.FlushMlbSoutheastAsiaDns(out m); }
        public bool RestoreBlueStacksDefaults(out string m) { return _blueStacks.RestoreBlueStacksDefaults(out m); }
        public bool CleanBlueStacksCrashpadReports(out long b, out string m) { return _blueStacks.CleanBlueStacksCrashpadReports(out b, out m); }
        public bool PurgeAndroidShaderDiskCache(out long b, out string m) { return _blueStacks.PurgeAndroidShaderDiskCache(out b, out m); }
        public bool FlushMlbbShaderCache(out long b, out string m) { return _blueStacks.FlushMlbbShaderCache(out b, out m); }
        public bool OptimizeBlueStacksVirtualDisk(out long b, out string m) { return _blueStacks.OptimizeBlueStacksVirtualDisk(out b, out m); }
        public bool FlushBlueStacksMidSessionRam(out long b, out string m) { return _blueStacks.FlushBlueStacksMidSessionRam(out b, out m); }
        public bool AutoPurgeStandbyMemoryBeforeMatch(out long b, out string m) { return _blueStacks.AutoPurgeStandbyMemoryBeforeMatch(out b, out m); }
        public bool ForceBlueStacksHighPerformanceGpu(out string m) { return _blueStacks.ForceBlueStacksHighPerformanceGpu(out m); }
        public bool UnparkBlueStacksAssignedCores(out string m) { return _blueStacks.UnparkBlueStacksAssignedCores(out m); }
        public bool PinBlueStacksToPerformanceCores(out string m) { return _blueStacks.PinBlueStacksToPerformanceCores(out m); }
        public bool ElevateBlueStacksIoPriority(out string m) { return _blueStacks.ElevateBlueStacksIoPriority(out m); }
        public bool AmplifyTurretAndLordSoundCues(out string m) { return _blueStacks.AmplifyTurretAndLordSoundCues(out m); }
        public bool AmplifyStealthHeroSoundCues(out string m) { return _blueStacks.AmplifyStealthHeroSoundCues(out m); }
        public bool AmplifySkillCooldownAudioCues(out string m) { return _blueStacks.AmplifySkillCooldownAudioCues(out m); }
        public bool TuneMobaSoundCueEqualizer(out string m) { return _blueStacks.TuneMobaSoundCueEqualizer(out m); }
        public string GetLordAndTurtleTimersMatrix() { return _blueStacks.GetLordAndTurtleTimersMatrix(); }
        public string GetRetributionBreakpointGuide() { return _blueStacks.GetRetributionBreakpointGuide(); }
        public string GetTargetingPrioritySetupGuide() { return _blueStacks.GetTargetingPrioritySetupGuide(); }
        public string GetLordBuffAndTurtleEconomyMatrix() { return _blueStacks.GetLordBuffAndTurtleEconomyMatrix(); }
        public string GetHeroLockModeGuide() { return _blueStacks.GetHeroLockModeGuide(); }
        public string GetLaneMinionBountyMatrix() { return _blueStacks.GetLaneMinionBountyMatrix(); }
        public string GetBattleSpellCooldownMatrix() { return _blueStacks.GetBattleSpellCooldownMatrix(); }
        public bool ApplyMythicGlorySetup(out string m) { return _blueStacks.ApplyMythicGlorySetup(out m); }
        public bool ApplyMythicImmortalCombo(out string m) { return _blueStacks.ApplyMythicImmortalCombo(out m); }
        public bool ApplyMythicRankedPreMatchArm(out string m) { return _blueStacks.ApplyMythicRankedPreMatchArm(out m); }
        public bool ApplyMythicalGloryDominanceSuite(out string m) { return _blueStacks.ApplyMythicalGloryDominanceSuite(out m); }
        public string GetRobloxStatus() { return _roblox.GetRobloxStatus(); }
        public bool UnlockRobloxFps(int fps, out string m) { return _roblox.UnlockRobloxFps(fps, out m); }
        public bool CleanRobloxCache(out long b, out string m) { return _roblox.CleanRobloxCache(out b, out m); }
        public bool DisableRobloxTelemetry(out string m) { return _roblox.DisableRobloxTelemetry(out m); }
        public bool SetRobloxGraphicsApiPreference(string api, out string m) { return _roblox.SetRobloxGraphicsApiPreference(api, out m); }
        public bool DisablePostProcessingBlur(out string m) { return _roblox.DisablePostProcessingBlur(out m); }
        public bool DisableTexturePreloading(out string m) { return _roblox.DisableTexturePreloading(out m); }
        public bool CleanRobloxCrashDumps(out long b, out string m) { return _roblox.CleanRobloxCrashDumps(out b, out m); }
        public bool KillStuckRobloxProcesses(out string m) { return _roblox.KillStuckRobloxProcesses(out m); }
        public bool ApplyRobloxEsportsPreset(out string m) { return _roblox.ApplyRobloxEsportsPreset(out m); }
        public string AuditRobloxInstallation() { return _roblox.AuditRobloxInstallation(); }
        public bool LockRobloxInputTimer(out string m) { return _roblox.LockRobloxInputTimer(out m); }
        public bool DisableRobloxCameraShake(out string m) { return _roblox.DisableRobloxCameraShake(out m); }
        public bool DisableWaterReflections(out string m) { return _roblox.DisableWaterReflections(out m); }
        public bool CleanRobloxHttpAssetCache(out long b, out string m) { return _roblox.CleanRobloxHttpAssetCache(out b, out m); }
        public bool ApplyRobloxUltraPotatoPreset(out string m) { return _roblox.ApplyRobloxUltraPotatoPreset(out m); }
        public bool DisableRobloxShadows(out string m) { return _roblox.DisableRobloxShadows(out m); }
        public bool SetRobloxTextureQuality(int q, out string m) { return _roblox.SetRobloxTextureQuality(q, out m); }
        public bool LimitRobloxBackgroundFps(int fps, out string m) { return _roblox.LimitRobloxBackgroundFps(fps, out m); }
        public bool ForceRobloxHighDpiBypass(out string m) { return _roblox.ForceRobloxHighDpiBypass(out m); }
        public string GetMicroProfilerGuide() { return _roblox.GetMicroProfilerGuide(); }
        public string GetMicroProfilerDiagnosticGuide() { return _roblox.GetMicroProfilerDiagnosticGuide(); }
        public bool OptimizeObbyWallHopKeyboardTimers(out string m) { return _roblox.OptimizeObbyWallHopKeyboardTimers(out m); }
        public bool RestoreDefaultObbyKeyboardTimers(out string m) { return _roblox.RestoreDefaultObbyKeyboardTimers(out m); }
        public bool DisableRobloxShadowMapRenderer(out string m) { return _roblox.DisableRobloxShadowMapRenderer(out m); }
        public bool SuppressSpellAndExplosionParticles(out string m) { return _roblox.SuppressSpellAndExplosionParticles(out m); }
        public bool SetRobloxFov110Competitive(out string m) { return _roblox.SetRobloxFov110Competitive(out m); }
        public bool RestoreRobloxDefaultFov(out string m) { return _roblox.RestoreRobloxDefaultFov(out m); }
        public bool SetRobloxCustomFov(int fov, out string m) { return _roblox.SetRobloxCustomFov(fov, out m); }
        public bool AmplifySpatialFootstepAudioRoblox(out string m) { return _roblox.AmplifySpatialFootstepAudioRoblox(out m); }
        public bool TriggerRobloxLuaGarbageCollection(out long b, out string m) { return _roblox.TriggerRobloxLuaGarbageCollection(out b, out m); }
        public bool AuditRegionalRobloxServersPing(out string m) { return _roblox.AuditRegionalRobloxServersPing(out m); }
        public string AuditRobloxServerLatency() { return _roblox.AuditRobloxServerLatency(); }
        public bool PurgeCachedUgcAssets(out long b, out string m) { return _roblox.PurgeCachedUgcAssets(out b, out m); }
        public bool UnlockRoblox165Fps(out string m) { return _roblox.UnlockRoblox165Fps(out m); }
        public bool UnlockRoblox240Fps(out string m) { return _roblox.UnlockRoblox240Fps(out m); }
        public bool UnlockRoblox360FpsUncapped(out string m) { return _roblox.UnlockRoblox360FpsUncapped(out m); }
        public bool DisablePostProcessShadersRoblox(out string m) { return _roblox.DisablePostProcessShadersRoblox(out m); }
        public bool OptimizeFoliageRenderDistance(out string m) { return _roblox.OptimizeFoliageRenderDistance(out m); }
        public bool ConfigureRawMouseFlicksRoblox(out string m) { return _roblox.ConfigureRawMouseFlicksRoblox(out m); }
        public bool DisableRobloxMouseSmoothing(out string m) { return _roblox.DisableRobloxMouseSmoothing(out m); }
        public bool OptimizeJumpInputResponsiveness(out string m) { return _roblox.OptimizeJumpInputResponsiveness(out m); }
        public string GetBedWarsGeneratorAndDiamondMatrix() { return _roblox.GetBedWarsGeneratorAndDiamondMatrix(); }
        public bool CleanRobloxVoiceChatAudioBuffers(out string m) { return _roblox.CleanRobloxVoiceChatAudioBuffers(out m); }
        public bool CleanRobloxVoiceChatCache(out long b, out string m) { return _roblox.CleanRobloxVoiceChatCache(out b, out m); }
        public bool EnforceDiscreteGpuForRoblox(out string m) { return _roblox.EnforceDiscreteGpuForRoblox(out m); }
        public bool ApplyBedWarsPvPChampionCombo(out string m) { return _roblox.ApplyBedWarsPvPChampionCombo(out m); }
        public bool DisableGlobalShadowMapsRoblox(out string m) { return _roblox.DisableGlobalShadowMapsRoblox(out m); }
        public string GetBedwarsSwordReachHitboxGuide() { return _roblox.GetBedwarsSwordReachHitboxGuide(); }
        public bool PurgeRobloxHttpWebCache(out long b, out string m) { return _roblox.PurgeRobloxHttpWebCache(out b, out m); }
        public string GetVelocityCancelKnockbackGuide() { return _roblox.GetVelocityCancelKnockbackGuide(); }
        public string GetRivalsGunfightFpsTuningGuide() { return _roblox.GetRivalsGunfightFpsTuningGuide(); }
        public bool ElevateRobloxCpuPriority(out string m) { return _roblox.ElevateRobloxCpuPriority(out m); }
        public bool ApplyBedwarsArsenalGrandChampionSuite(out string m) { return _roblox.ApplyBedwarsArsenalGrandChampionSuite(out m); }
        public bool ApplyRivalsArsenalCombatPreset(out string m) { return _roblox.ApplyRivalsArsenalCombatPreset(out m); }
        public bool ApplyRobloxZeroDrawbackPerformanceSuite(out string m) { return _roblox.ApplyRobloxZeroDrawbackPerformanceSuite(out m); }
        public bool RestoreRobloxZeroDrawbackPerformanceSuite(out string m) { return _roblox.RestoreRobloxZeroDrawbackPerformanceSuite(out m); }
        public bool IsRobloxZeroDrawbackPerformanceSuiteActive() { return _roblox.IsRobloxZeroDrawbackPerformanceSuiteActive(); }
        public bool UnlockStorageHuntersRenderDistance(out string m) { return _roblox.UnlockStorageHuntersRenderDistance(out m); }
        public bool RestoreRobloxRenderDistance(out string m) { return _roblox.RestoreRobloxRenderDistance(out m); }
        public bool IsStorageHuntersRenderDistanceUnlocked() { return _roblox.IsStorageHuntersRenderDistanceUnlocked(); }
        public bool IsRobloxFlagActive(string flag, string exp) { return _roblox.IsRobloxFlagActive(flag, exp); }
        public bool DisableHeavyParticleEmitters(out string m) { return _roblox.DisableHeavyParticleEmitters(out m); }
        public bool DisableScreenDamageVignette(out string m) { return _roblox.DisableScreenDamageVignette(out m); }
        public bool EnableInstantMapStreaming(out string m) { return _roblox.EnableInstantMapStreaming(out m); }
        public bool OptimizeRobloxSpatialAudio(out string m) { return _roblox.OptimizeRobloxSpatialAudio(out m); }
        public bool EnableNativeFpsDisplay(out string m) { return _roblox.EnableNativeFpsDisplay(out m); }
        public string GetRobloxHyperionStatus() { return _roblox.GetRobloxHyperionStatus(); }
        public bool DisableRobloxPowerThrottling(out string m) { return _roblox.DisableRobloxPowerThrottling(out m); }
        public string GetRobloxShooterCrosshairGuide() { return _roblox.GetRobloxShooterCrosshairGuide(); }
        public bool DisableGlobalShadowsForClarity(out string m) { return _roblox.DisableGlobalShadowsForClarity(out m); }
        public bool EnforceZeroLatencyObbyKeyboard(out string m) { return _roblox.EnforceZeroLatencyObbyKeyboard(out m); }
        public bool SuppressParticleEmitters(out string m) { return _roblox.SuppressParticleEmitters(out m); }
        public string AuditRobloxServerRouting() { return _roblox.AuditRobloxServerRouting(); }
        public bool PurgeRobloxHttpAssetCache(out long b, out string m) { return _roblox.PurgeRobloxHttpAssetCache(out b, out m); }
        public bool EnforceBedWarsUltrawideFov(out string m) { return _roblox.EnforceBedWarsUltrawideFov(out m); }
        public bool OptimizeRobloxSpatialAudioBuffer(out string m) { return _roblox.OptimizeRobloxSpatialAudioBuffer(out m); }
        public bool DeBloatRobloxWorkingSet(out long b, out string m) { return _roblox.DeBloatRobloxWorkingSet(out b, out m); }
        public bool ApplyCompetitiveBedwarsPreset(out string m) { return _roblox.ApplyCompetitiveBedwarsPreset(out m); }
        public bool ConfigureRobloxCrosshairSettings(out string m) { return _roblox.ConfigureRobloxCrosshairSettings(out m); }
        public string GetLeagueConfigPath() { return _league.GetLeagueConfigPath(); }
        public string GetLeagueStatus() { return _league.GetLeagueStatus(); }
        public string GetLeagueSafetyStatus() { return _league.GetLeagueSafetyStatus(); }
        public bool OptimizeLeagueGameConfig(out string m) { return _league.OptimizeLeagueGameConfig(out m); }
        public bool RestoreLeagueGameConfig(out string m) { return _league.RestoreLeagueGameConfig(out m); }
        public bool DisableInkingShader(out string m) { return _league.DisableInkingShader(out m); }
        public bool DisableEyeCandyAndRiverCritters(out string m) { return _league.DisableEyeCandyAndRiverCritters(out m); }
        public bool DisableCharacterCelShading(out string m) { return _league.DisableCharacterCelShading(out m); }
        public bool SetEnvironmentQualityLow(out string m) { return _league.SetEnvironmentQualityLow(out m); }
        public bool EnableInstantSmartCast(out string m) { return _league.EnableInstantSmartCast(out m); }
        public bool ConfigureAttackMoveOnCursor(bool en, out string m) { return _league.ConfigureAttackMoveOnCursor(en, out m); }
        public bool MuteRiverAmbientNoise(out string m) { return _league.MuteRiverAmbientNoise(out m); }
        public bool OverrideMinimapScaleBeyondCap(double sc, out string m) { return _league.OverrideMinimapScaleBeyondCap(sc, out m); }
        public bool DisableScreenShakeAndLowHpFlash(out string m) { return _league.DisableScreenShakeAndLowHpFlash(out m); }
        public bool DisableAutoAcquireTarget(out string m) { return _league.DisableAutoAcquireTarget(out m); }
        public bool ApplyLeagueVanguardThreadShield(out string m) { return _league.ApplyLeagueVanguardThreadShield(out m); }
        public bool ConfigureQuickCastWithIndicator(bool en, out string m) { return _league.ConfigureQuickCastWithIndicator(en, out m); }
        public bool ConfigureCameraDecoupleOnRespawn(bool d, out string m) { return _league.ConfigureCameraDecoupleOnRespawn(d, out m); }
        public bool ConfigureEyeCandySuppression(bool s, out string m) { return _league.ConfigureEyeCandySuppression(s, out m); }
        public bool ConfigureTargetChampionsOnlyBorder(out string m) { return _league.ConfigureTargetChampionsOnlyBorder(out m); }
        public bool TuneMinimapFlipPosition(bool left, out string m) { return _league.TuneMinimapFlipPosition(left, out m); }
        public bool ConfigureChatScale(double sc, out string m) { return _league.ConfigureChatScale(sc, out m); }
        public bool ConfigureChampionRangeIndicator(bool s, out string m) { return _league.ConfigureChampionRangeIndicator(s, out m); }
        public bool OptimizeLeagueMovementQueueBuffer(out string m) { return _league.OptimizeLeagueMovementQueueBuffer(out m); }
        public bool ConfigureCloseClientOnGameStart(bool c, out string m) { return _league.ConfigureCloseClientOnGameStart(c, out m); }
        public bool DisableLeagueEmoteSpamDelay(out string m) { return _league.DisableLeagueEmoteSpamDelay(out m); }
        public bool LockLeagueRendererD3D9Bypass(out string m) { return _league.LockLeagueRendererD3D9Bypass(out m); }
        public bool ConfigureTargetChampionsOnlyToggle(bool en, out string m) { return _league.ConfigureTargetChampionsOnlyToggle(en, out m); }
        public bool LockCursorToLeagueWindow(out string m) { return _league.LockCursorToLeagueWindow(out m); }
        public bool EnableAttackMoveOnCursor(out string m) { return _league.EnableAttackMoveOnCursor(out m); }
        public bool EnableTargetChampionsOnlyToggle(out string m) { return _league.EnableTargetChampionsOnlyToggle(out m); }
        public bool TuneCameraSmoothnessAndSnap(out string m) { return _league.TuneCameraSmoothnessAndSnap(out m); }
        public bool OptimizeLeaguePacketBuffering(out string m) { return _league.OptimizeLeaguePacketBuffering(out m); }
        public bool ShieldLeagueFromVanguardInterference(out string m) { return _league.ShieldLeagueFromVanguardInterference(out m); }
        public bool CleanLeagueReplaysAndDumps(out long b, out string m) { return _league.CleanLeagueReplaysAndDumps(out b, out m); }
        public bool CleanLeagueChromiumCache(out long b, out string m) { return _league.CleanLeagueChromiumCache(out b, out m); }
        public bool CleanLeagueLogsAndWebCaches(out long b, out string m) { return _league.CleanLeagueLogsAndWebCaches(out b, out m); }
        public bool CleanLeagueClientMemoryLeak(out long b, out string m) { return _league.CleanLeagueClientMemoryLeak(out b, out m); }
        public bool PurgeLeagueCustomItemSets(out long b, out string m) { return _league.PurgeLeagueCustomItemSets(out b, out m); }
        public bool PurgeLeagueCustomItemSetsCache(out long b, out string m) { return _league.PurgeLeagueCustomItemSetsCache(out b, out m); }
        public bool AmplifyDangerPingAudio(out string m) { return _league.AmplifyDangerPingAudio(out m); }
        public bool AmplifyTrueDamageAudioCues(out string m) { return _league.AmplifyTrueDamageAudioCues(out m); }
        public bool OptimizeTeamfightSoundFrequencies(out string m) { return _league.OptimizeTeamfightSoundFrequencies(out m); }
        public string GetObjectiveSmiteCalculatorGuide() { return _league.GetObjectiveSmiteCalculatorGuide(); }
        public string GetSummonerAndCampTimersMatrix() { return _league.GetSummonerAndCampTimersMatrix(); }
        public string GetWaveManagementAndFreezeMatrix() { return _league.GetWaveManagementAndFreezeMatrix(); }
        public string GetDragonSoulAndElderMatrix() { return _league.GetDragonSoulAndElderMatrix(); }
        public string GetTrickWardVisionGuide() { return _league.GetTrickWardVisionGuide(); }
        public string GetJungleRespawnTimersDetailMatrix() { return _league.GetJungleRespawnTimersDetailMatrix(); }
        public string GetWaveManagementSlowPushGuide() { return _league.GetWaveManagementSlowPushGuide(); }
        public string GetTurretPlatingBountyMatrix() { return _league.GetTurretPlatingBountyMatrix(); }
        public string GetTeleportChannelMechanicsGuide() { return _league.GetTeleportChannelMechanicsGuide(); }
        public string GetSummonerSpellCooldownGuide() { return _league.GetSummonerSpellCooldownGuide(); }
        public bool ApplyLeagueMasterPreset(out string m) { return _league.ApplyLeagueMasterPreset(out m); }
        public bool ApplyChallengerAdcConfig(out string m) { return _league.ApplyChallengerAdcConfig(out m); }
        public bool ApplyChallengerGrandmasterCombo(out string m) { return _league.ApplyChallengerGrandmasterCombo(out m); }
        public bool ApplyAdcEsportsCompetitivePreset(out string m) { return _league.ApplyAdcEsportsCompetitivePreset(out m); }
        public bool ApplyChallengerApexMacroCombo(out string m) { return _league.ApplyChallengerApexMacroCombo(out m); }
        public string GetVanguardHealthStatus() { return _valorant.GetVanguardHealthStatus(); }
        public string GetVanguardSafetyAssurance() { return _valorant.GetVanguardSafetyAssurance(); }
        public string AuditVanguardCleanBootIntegrity() { return _valorant.AuditVanguardCleanBootIntegrity(); }
        public bool StabilizeVanguardIoPriority(out string m) { return _valorant.StabilizeVanguardIoPriority(out m); }
        public bool ShieldVanguardRealtimeIo(out string m) { return _valorant.ShieldVanguardRealtimeIo(out m); }
        public bool ThrottleVanguardHelperService(out string m) { return _valorant.ThrottleVanguardHelperService(out m); }
        public string AuditRiotDirectRoutingNodes() { return _valorant.AuditRiotDirectRoutingNodes(); }
        public string AuditRiotDirectRoutingPing() { return _valorant.AuditRiotDirectRoutingPing(); }
        public bool AuditSubnetPingRouting(out string m) { return _valorant.AuditSubnetPingRouting(out m); }
        public bool VerifyRawInputBuffer(out string m) { return _valorant.VerifyRawInputBuffer(out m); }
        public bool EnforceRawMouseReporting(out string m) { return _valorant.EnforceRawMouseReporting(out m); }
        public bool AuditRawInputBufferIntegrity(out string m) { return _valorant.AuditRawInputBufferIntegrity(out m); }
        public bool FixValorantAltTabBlackScreen(out string m) { return _valorant.FixValorantAltTabBlackScreen(out m); }
        public bool EnforceValorantExclusiveFullscreenDisplay(out string m) { return _valorant.EnforceValorantExclusiveFullscreenDisplay(out m); }
        public bool VerifyDirectFlipPresentationMode(out string m) { return _valorant.VerifyDirectFlipPresentationMode(out m); }
        public bool DisableFullscreenOptimizationsForValorant(out string m) { return _valorant.DisableFullscreenOptimizationsForValorant(out m); }
        public bool DisableWindowsPointerPrecision(out string m) { return _valorant.DisableWindowsPointerPrecision(out m); }
        public bool ForceValorantHighPerformanceGpu(out string m) { return _valorant.ForceValorantHighPerformanceGpu(out m); }
        public bool EnforceDirectX11FeatureLevel(out string m) { return _valorant.EnforceDirectX11FeatureLevel(out m); }
        public bool EnforceGpuFullScalingAspect(out string m) { return _valorant.EnforceGpuFullScalingAspect(out m); }
        public bool LockGpuMaximumPerformancePowerState(out string m) { return _valorant.LockGpuMaximumPerformancePowerState(out m); }
        public bool EnforceNvidiaReflexUltraProfile(out string m) { return _valorant.EnforceNvidiaReflexUltraProfile(out m); }
        public bool FlushWindowsDnsForValorant(out string m) { return _valorant.FlushWindowsDnsForValorant(out m); }
        public bool VerifyValorantLowLatencyRegistry(out string m) { return _valorant.VerifyValorantLowLatencyRegistry(out m); }
        public bool RestoreValorantDefaults(out string m) { return _valorant.RestoreValorantDefaults(out m); }
        public bool AccenuateValorantFootstepsAndDefuse(out string m) { return _valorant.AccenuateValorantFootstepsAndDefuse(out m); }
        public bool AmplifyMollyAndDefuseAudioCues(out string m) { return _valorant.AmplifyMollyAndDefuseAudioCues(out m); }
        public bool AmplifySovaAndFadeScanAudio(out string m) { return _valorant.AmplifySovaAndFadeScanAudio(out m); }
        public string ConfigureGunshotSoundDampening() { return _valorant.ConfigureGunshotSoundDampening(); }
        public bool ConvertStretchedResolutionSens(double s, out string m) { return _valorant.ConvertStretchedResolutionSens(s, out m); }
        public bool ThrottleBackgroundAppsDuringClutch(out string m) { return _valorant.ThrottleBackgroundAppsDuringClutch(out m); }
        public bool DisableWindowsGameDvrCapture(out string m) { return _valorant.DisableWindowsGameDvrCapture(out m); }
        public bool SuppressBackgroundOverlayHooks(out string m) { return _valorant.SuppressBackgroundOverlayHooks(out m); }
        public bool EngageFocusAssistClutchMode(out string m) { return _valorant.EngageFocusAssistClutchMode(out m); }
        public bool CleanValorantCrashesAndLogs(out long b, out string m) { return _valorant.CleanValorantCrashesAndLogs(out b, out m); }
        public bool CleanRiotClientLogs(out long b, out string m) { return _valorant.CleanRiotClientLogs(out b, out m); }
        public bool CleanValorantLogsAndCaches(out long b, out string m) { return _valorant.CleanValorantLogsAndCaches(out b, out m); }
        public bool CleanValorantStaleCrashLogs(out long b, out string m) { return _valorant.CleanValorantStaleCrashLogs(out b, out m); }
        public bool CleanValorantWebBrowserCache(out long b, out string m) { return _valorant.CleanValorantWebBrowserCache(out b, out m); }
        public string GetCompetitiveCrosshairReticles() { return _valorant.GetCompetitiveCrosshairReticles(); }
        public string GetSpikeTimingAndDefuseMatrix() { return _valorant.GetSpikeTimingAndDefuseMatrix(); }
        public string GetProRadarMinimapGuide() { return _valorant.GetProRadarMinimapGuide(); }
        public string GetEnemyOutlineColorMatrix() { return _valorant.GetEnemyOutlineColorMatrix(); }
        public string GetSpikeDefuseAudioMatrix() { return _valorant.GetSpikeDefuseAudioMatrix(); }
        public string GetDemon1AndAspasCrosshairMatrix() { return _valorant.GetDemon1AndAspasCrosshairMatrix(); }
        public string ConfigureWindowsLoudnessEqualizationGuide() { return _valorant.ConfigureWindowsLoudnessEqualizationGuide(); }
        public string GetUltimatePointEconomyMatrix() { return _valorant.GetUltimatePointEconomyMatrix(); }
        public string GetWeaponAccuracyResetMatrix() { return _valorant.GetWeaponAccuracyResetMatrix(); }
        public string GetRoundEconomyBuyMatrix() { return _valorant.GetRoundEconomyBuyMatrix(); }
        public string GetSurrenderAndRemakeMatrix() { return _valorant.GetSurrenderAndRemakeMatrix(); }
        public string GetStretchedCrosshairAdvisor() { return _valorant.GetStretchedCrosshairAdvisor(); }
        public bool ApplyValorantEsportsMode(out string m) { return _valorant.ApplyValorantEsportsMode(out m); }
        public bool ApplyRadiantMatchPreArm(out string m) { return _valorant.ApplyRadiantMatchPreArm(out m); }
        public bool ApplyVctChampionsCombo(out string m) { return _valorant.ApplyVctChampionsCombo(out m); }
        public bool ApplyRadiantRankedPreArmPackage(out string m) { return _valorant.ApplyRadiantRankedPreArmPackage(out m); }
        public bool ApplyRadiantImmortalsTournamentSuite(out string m) { return _valorant.ApplyRadiantImmortalsTournamentSuite(out m); }
        public string GetTekkenFramePacingStatus() { return _tekken.GetTekkenFramePacingStatus(); }
        public string GetTekkenSafetyStatus() { return _tekken.GetTekkenSafetyStatus(); }
        public bool LockTekken60FpsFramePacing(out string m) { return _tekken.LockTekken60FpsFramePacing(out m); }
        public bool EnforceTekkenStrict60FpsNoVsync(out string m) { return _tekken.EnforceTekkenStrict60FpsNoVsync(out m); }
        public bool LockTekken60FpsLimiter(out string m) { return _tekken.LockTekken60FpsLimiter(out m); }
        public bool EnforceBorderless60FpsMode(out string m) { return _tekken.EnforceBorderless60FpsMode(out m); }
        public bool DisableTekkenMotionBlurAndAberration(out string m) { return _tekken.DisableTekkenMotionBlurAndAberration(out m); }
        public bool DisableTekkenMotionBlurEngineIni(out string m) { return _tekken.DisableTekkenMotionBlurEngineIni(out m); }
        public bool DisableTekkenDepthOfField(out string m) { return _tekken.DisableTekkenDepthOfField(out m); }
        public bool DisableFilmGrainAndLensFlare(out string m) { return _tekken.DisableFilmGrainAndLensFlare(out m); }
        public bool RestoreTekkenDefaults(out string m) { return _tekken.RestoreTekkenDefaults(out m); }
        public bool VerifyGamepadPolling(out string m) { return _tekken.VerifyGamepadPolling(out m); }
        public bool AuditControllerPollingRate(out string m) { return _tekken.AuditControllerPollingRate(out m); }
        public bool LockJustFrameInputPolling(out string m) { return _tekken.LockJustFrameInputPolling(out m); }
        public bool ShieldArcadeStickUsbBuffer(out string m) { return _tekken.ShieldArcadeStickUsbBuffer(out m); }
        public bool ShieldArcadeStickUsbLatency(out string m) { return _tekken.ShieldArcadeStickUsbLatency(out m); }
        public bool UnshieldArcadeStickUsbBuffer(out string m) { return _tekken.UnshieldArcadeStickUsbBuffer(out m); }
        public bool ConfigureZeroDelayKeyboardDebounce(out string m) { return _tekken.ConfigureZeroDelayKeyboardDebounce(out m); }
        public bool DisableGamepadPowerSleepSuspension(out string m) { return _tekken.DisableGamepadPowerSleepSuspension(out m); }
        public bool OptimizeFightStickUsbPolling(out string m) { return _tekken.OptimizeFightStickUsbPolling(out m); }
        public bool PreventGamepadUsbSelectiveSuspend(out string m) { return _tekken.PreventGamepadUsbSelectiveSuspend(out m); }
        public string AuditFightingGameRollbackLatency() { return _tekken.AuditFightingGameRollbackLatency(); }
        public string AuditRollbackNetcodePacketJitter() { return _tekken.AuditRollbackNetcodePacketJitter(); }
        public bool OptimizeTekkenRollbackP2pSockets(out string m) { return _tekken.OptimizeTekkenRollbackP2pSockets(out m); }
        public bool OptimizeTekkenRollbackTcpNoDelay(out string m) { return _tekken.OptimizeTekkenRollbackTcpNoDelay(out m); }
        public bool AccentuateCounterHitAndWallSplatAudio(out string m) { return _tekken.AccentuateCounterHitAndWallSplatAudio(out m); }
        public bool AmplifyLowParryAudioCues(out string m) { return _tekken.AmplifyLowParryAudioCues(out m); }
        public bool AmplifyBreakThrowAudioCues(out string m) { return _tekken.AmplifyBreakThrowAudioCues(out m); }
        public bool BoostCounterHitSoundCues(out string m) { return _tekken.BoostCounterHitSoundCues(out m); }
        public string GetTekkenPunishmentFrameDataMatrix() { return _tekken.GetTekkenPunishmentFrameDataMatrix(); }
        public string GetElectricWindGodFistTimingMatrix() { return _tekken.GetElectricWindGodFistTimingMatrix(); }
        public string GetWhiffPunishFrameMatrix() { return _tekken.GetWhiffPunishFrameMatrix(); }
        public string GetWallBounceAndFloorBreakMatrix() { return _tekken.GetWallBounceAndFloorBreakMatrix(); }
        public string GetCounterHitConfirmGuide() { return _tekken.GetCounterHitConfirmGuide(); }
        public string GetRageArtVsRageDriveMatrix() { return _tekken.GetRageArtVsRageDriveMatrix(); }
        public string GetPunishFrameCheatSheet() { return _tekken.GetPunishFrameCheatSheet(); }
        public string GetSidestepTrackingGuide() { return _tekken.GetSidestepTrackingGuide(); }
        public bool ForceTekkenHighPerformanceGpu(out string m) { return _tekken.ForceTekkenHighPerformanceGpu(out m); }
        public bool DisableFullscreenOptimizationsForTekken(out string m) { return _tekken.DisableFullscreenOptimizationsForTekken(out m); }
        public bool LockTekkenProcessAffinityToPCores(out string m) { return _tekken.LockTekkenProcessAffinityToPCores(out m); }
        public bool PinTekkenToPerformanceCores(out string m) { return _tekken.PinTekkenToPerformanceCores(out m); }
        public bool PreventCpuCoreParkingDuringMatch(out string m) { return _tekken.PreventCpuCoreParkingDuringMatch(out m); }
        public bool MinimiseDpcLatency(out string m) { return _tekken.MinimiseDpcLatency(out m); }
        public bool PrioritizeTekkenProcess(out string m) { return _tekken.PrioritizeTekkenProcess(out m); }
        public bool BoostTekkenTextureStreamingPool(out string m) { return _tekken.BoostTekkenTextureStreamingPool(out m); }
        public bool LockHighResolution05msTimerTekken(out string m) { return _tekken.LockHighResolution05msTimerTekken(out m); }
        public bool DisablePowerThrottlingForTekken(out string m) { return _tekken.DisablePowerThrottlingForTekken(out m); }
        public bool DisableWindowsGameBarRecording(out string m) { return _tekken.DisableWindowsGameBarRecording(out m); }
        public bool SuppressDpcLatencyForJustFrames(out string m) { return _tekken.SuppressDpcLatencyForJustFrames(out m); }
        public bool EnforceDirectFlipExclusive60Fps(out string m) { return _tekken.EnforceDirectFlipExclusive60Fps(out m); }
        public bool CleanTekkenCrashDumps(out long b, out string m) { return _tekken.CleanTekkenCrashDumps(out b, out m); }
        public bool CleanTekkenGhostAndReplayData(out long b, out string m) { return _tekken.CleanTekkenGhostAndReplayData(out b, out m); }
        public bool PurgeGhostBattlesAndTelemetry(out long b, out string m) { return _tekken.PurgeGhostBattlesAndTelemetry(out b, out m); }
        public bool CleanTekken8GhostAndReplayTelemetry(out long b, out string m) { return _tekken.CleanTekken8GhostAndReplayTelemetry(out b, out m); }
        public bool CleanDirectXShaderCacheTekken(out long b, out string m) { return _tekken.CleanDirectXShaderCacheTekken(out b, out m); }
        public bool PurgeTekkenPipelineShaders(out long b, out string m) { return _tekken.PurgeTekkenPipelineShaders(out b, out m); }
        public bool ApplyTekkenTournamentMode(out string m) { return _tekken.ApplyTekkenTournamentMode(out m); }
        public bool ApplyEvoGrandFinalsPreArm(out string m) { return _tekken.ApplyEvoGrandFinalsPreArm(out m); }
        public bool ApplyEvoChampionCombo(out string m) { return _tekken.ApplyEvoChampionCombo(out m); }
        public bool ApplyTekkenGrandFinalsPreArm(out string m) { return _tekken.ApplyTekkenGrandFinalsPreArm(out m); }
        public bool ApplyIronFistMasterTournamentSuite(out string m) { return _tekken.ApplyIronFistMasterTournamentSuite(out m); }
        public string GetCs2LaunchOptions() { return _otherGames.GetCs2LaunchOptions(); }
        public string GetCs2AutoExecEsports() { return _otherGames.GetCs2AutoExecEsports(); }
        public string GetCs2SafetyStatus() { return _otherGames.GetCs2SafetyStatus(); }
        public bool DeployAutoExecToCs2(out string m) { return _otherGames.DeployAutoExecToCs2(out m); }
        public bool PurgeSteamWebHelperRam(out long b, out string m) { return _otherGames.PurgeSteamWebHelperRam(out b, out m); }
        public bool CleanCs2CrashReports(out long b, out string m) { return _otherGames.CleanCs2CrashReports(out b, out m); }
        public bool LockCs2SubTickTimer(out string m) { return _otherGames.LockCs2SubTickTimer(out m); }
        public bool PrioritizeCs2Process(out string m) { return _otherGames.PrioritizeCs2Process(out m); }
        public bool SetCs2NetworkPriority(out string m) { return _otherGames.SetCs2NetworkPriority(out m); }
        public bool ForceCs2HighPerformanceGpu(out string m) { return _otherGames.ForceCs2HighPerformanceGpu(out m); }
        public bool DisableFullscreenOptimizationsForCs2(out string m) { return _otherGames.DisableFullscreenOptimizationsForCs2(out m); }
        public bool OptimizeNetworkMtuValidation(out string m) { return _otherGames.OptimizeNetworkMtuValidation(out m); }
        public bool CleanValveCrashHandlerArtifacts(out long b, out string m) { return _otherGames.CleanValveCrashHandlerArtifacts(out b, out m); }
        public string GetCs2CrispAudioEqGuide() { return _otherGames.GetCs2CrispAudioEqGuide(); }
        public bool ApplyCs2ProArenaPackage(out string m) { return _otherGames.ApplyCs2ProArenaPackage(out m); }
        public bool DeployRunJumpThrowBinding(out string m) { return _otherGames.DeployRunJumpThrowBinding(out m); }
        public bool DeployInstantBombDropBinding(out string m) { return _otherGames.DeployInstantBombDropBinding(out m); }
        public bool DeploySubTickDecalsAndAudioNormalizer(out string m) { return _otherGames.DeploySubTickDecalsAndAudioNormalizer(out m); }
        public bool DeployRadarZoomToggleBinding(out string m) { return _otherGames.DeployRadarZoomToggleBinding(out m); }
        public bool DeployViewmodelSteadyBinding(out string m) { return _otherGames.DeployViewmodelSteadyBinding(out m); }
        public bool CleanCs2WorkshopCustomAssets(out long b, out string m) { return _otherGames.CleanCs2WorkshopCustomAssets(out b, out m); }
        public bool DeploySubTickInterpClamping(out string m) { return _otherGames.DeploySubTickInterpClamping(out m); }
        public string Get4By3StretchedSetupGuide() { return _otherGames.Get4By3StretchedSetupGuide(); }
        public string AuditVacSessionIntegrity() { return _otherGames.AuditVacSessionIntegrity(); }
        public bool ApplyCs2MajorFinalPreArm(out string m) { return _otherGames.ApplyCs2MajorFinalPreArm(out m); }
        public string GetMinecraftJvmFlags(int r = 4) { return _otherGames.GetMinecraftJvmFlags(r); }
        public bool CleanMinecraftLogs(out long b, out string m) { return _otherGames.CleanMinecraftLogs(out b, out m); }
        public string GetSodiumOptimizationGuide() { return _otherGames.GetSodiumOptimizationGuide(); }
        public bool CleanJavaErrorLogs(out long b, out string m) { return _otherGames.CleanJavaErrorLogs(out b, out m); }
        public bool ForceMinecraftHighPerformanceGpu(out string m) { return _otherGames.ForceMinecraftHighPerformanceGpu(out m); }
        public bool DisableStickyKeysShortcuts(out string m) { return _otherGames.DisableStickyKeysShortcuts(out m); }
        public string GetShenandoahGcFlags(int r = 6) { return _otherGames.GetShenandoahGcFlags(r); }
        public bool CleanMinecraftCachedAssets(out long b, out string m) { return _otherGames.CleanMinecraftCachedAssets(out b, out m); }
        public string AuditInstalledModLoaders() { return _otherGames.AuditInstalledModLoaders(); }
        public bool ApplyMinecraftPvPPreset(out string m) { return _otherGames.ApplyMinecraftPvPPreset(out m); }
        public string GetApexLaunchOptions() { return _otherGames.GetApexLaunchOptions(); }
        public string GetDota2LaunchOptions() { return _otherGames.GetDota2LaunchOptions(); }
        public bool ForceDedicatedGpuForGame(string exe, out string m) { return _otherGames.ForceDedicatedGpuForGame(exe, out m); }
        public bool DisableFullscreenOptimizationsForGame(string exe, out string m) { return _otherGames.DisableFullscreenOptimizationsForGame(exe, out m); }
        public bool FlushDnsForOnlineMatch(out string m) { return _otherGames.FlushDnsForOnlineMatch(out m); }
        public bool PurgeStandbyRamBeforeMatch(out long b, out string m) { return _otherGames.PurgeStandbyRamBeforeMatch(out b, out m); }
        public string ValidateAntiCheatSafeProfile(string g) { return _otherGames.ValidateAntiCheatSafeProfile(g); }
        public bool ApplyUniversalEsportsPreArm(string prof, string exe, out string m) { return _otherGames.ApplyUniversalEsportsPreArm(prof, exe, out m); }
        public bool Optimize189PvPHitRegistration(out string m) { return _otherGames.Optimize189PvPHitRegistration(out m); }
        public bool DisableStickyKeysAccessibilityPopups(out string m) { return _otherGames.DisableStickyKeysAccessibilityPopups(out m); }
        public bool ConfigureLowFogAndParticlesMode(out string m) { return _otherGames.ConfigureLowFogAndParticlesMode(out m); }
        public string CalculateDynamicJvmHeap() { return _otherGames.CalculateDynamicJvmHeap(); }
        public bool PrioritizeChunkWorkerThreads(out string m) { return _otherGames.PrioritizeChunkWorkerThreads(out m); }
        public bool CleanMinecraftOldScreenshotsAndCrashes(out long b, out string m) { return _otherGames.CleanMinecraftOldScreenshotsAndCrashes(out b, out m); }
        public bool EnableFullbrightGammaHack(out string m) { return _otherGames.EnableFullbrightGammaHack(out m); }
        public bool DisableCaveAmbientSoundSpikes(out string m) { return _otherGames.DisableCaveAmbientSoundSpikes(out m); }
        public string AuditSystemJavaRuntimeArchitecture() { return _otherGames.AuditSystemJavaRuntimeArchitecture(); }
        public bool ApplyHypixelPvPArenaPreArm(out string m) { return _otherGames.ApplyHypixelPvPArenaPreArm(out m); }
        public bool ConfigureFortnitePerformanceMode(out string m) { return _otherGames.ConfigureFortnitePerformanceMode(out m); }
        public string ConfigureApexSuperglideFpsCap() { return _otherGames.ConfigureApexSuperglideFpsCap(); }
        public bool DeployDota2FastRightClickAttack(out string m) { return _otherGames.DeployDota2FastRightClickAttack(out m); }
        public bool OptimizeGenshinStarRailPacing(out string m) { return _otherGames.OptimizeGenshinStarRailPacing(out m); }
        public string GetUniversalCrosshairContrastGuide() { return _otherGames.GetUniversalCrosshairContrastGuide(); }
        public bool ThrottleBackgroundBrowsersDuringMatch(out string m) { return _otherGames.ThrottleBackgroundBrowsersDuringMatch(out m); }
        public bool StabilizeAudioEngineAffinity(out string m) { return _otherGames.StabilizeAudioEngineAffinity(out m); }
        public bool ConfigureRouterQoSDscpTagging(out string m) { return _otherGames.ConfigureRouterQoSDscpTagging(out m); }
        public bool PurgeUncompressedStandbyRam(out long b, out string m) { return _otherGames.PurgeUncompressedStandbyRam(out b, out m); }
        public bool ApplyUniversalEsportsTournamentPreArm(string prof, string exe, out string m) { return _otherGames.ApplyUniversalEsportsTournamentPreArm(prof, exe, out m); }
        public bool SetProcessIoPriority(string exe, int io, out string m) { return ProcessTunerHelper.SetProcessIoPriority(exe, io, out m); }
        public bool DisableProcessPowerThrottling(string exe, out string m) { return ProcessTunerHelper.DisableProcessPowerThrottling(exe, out m); }
        public bool SetProcessPagePriority(string exe, int page, out string m) { return ProcessTunerHelper.SetProcessPagePriority(exe, page, out m); }
        public bool ConfigureDscpQoSPolicy(string pol, string exe, int dscp, out string m) { return ProcessTunerHelper.ConfigureDscpQoSPolicy(pol, exe, dscp, out m); }
        public bool ProtectWorkingSet(string proc, out string m) { return ProcessTunerHelper.ProtectWorkingSet(proc, out m); }
        public bool DisableUniversalStickyKeys(out string m) { return ProcessTunerHelper.DisableUniversalStickyKeys(out m); }
        public bool EnforceRawMouseInputPacing(out string m) { return ProcessTunerHelper.EnforceRawMouseInputPacing(out m); }
        public bool RestoreMouseInputPacing(out string m) { return ProcessTunerHelper.RestoreMouseInputPacing(out m); }
        public bool VerifyHighPollingMouseBuffer(out string m) { return ProcessTunerHelper.EnforceRawMouseInputPacing(out m); }
        public bool ApplyWuWaZeroDrawbackSuite(out string message) { return WutheringWaves.ApplyWuWaZeroDrawbackSuite(out message); }
        public bool RestoreWuWaZeroDrawbackSuite(out string message) { return WutheringWaves.RestoreWuWaZeroDrawbackSuite(out message); }
        public bool IsWuWaZeroDrawbackSuiteActive() { return WutheringWaves.IsWuWaZeroDrawbackSuiteActive(); }
        public bool ApplyWuWaEngineIniTuning(out string message) { return WutheringWaves.ApplyWuWaEngineIniTuning(out message); }
        public bool RestoreWuWaEngineIniTuning(out string message) { return WutheringWaves.RestoreWuWaEngineIniTuning(out message); }
        public bool IsWuWaEngineIniTuned() { return WutheringWaves.IsWuWaEngineIniTuned(); }
        public bool EnforceDiscreteGpuForWuWa(out string message) { return WutheringWaves.EnforceDiscreteGpuForWuWa(out message); }
        public bool DisableWuWaFullscreenOptimizations(out string message) { return WutheringWaves.DisableWuWaFullscreenOptimizations(out message); }
        public bool IsWuWaGpuPreferenceActive() { return WutheringWaves.IsWuWaGpuPreferenceActive(); }
        public bool IsWuWaFullscreenOptDisabled() { return WutheringWaves.IsWuWaFullscreenOptDisabled(); }
    }
}
