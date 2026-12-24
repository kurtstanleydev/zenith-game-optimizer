using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using ZenithOptimizer.Models;

namespace ZenithOptimizer.Services
{
    public class RunningAppInfo
    {
        public string ProcessName { get; set; }
        public string WindowTitle { get; set; }
        public int ProcessId { get; set; }
    }

    public partial class ProcessMonitorService : IDisposable
    {
        private const long IdleTrimThresholdBytes = 12L * 1024 * 1024;
        private readonly Timer _monitorTimer;
        private readonly List<GameProfile> _profiles;
        private readonly OptimizationSettings _settings;
        private readonly TimerResolutionEngine _timerEngine;
        private readonly PriorityAffinityEngine _priorityEngine;
        private readonly MemoryPurgeService _memoryService;
        private readonly PowerPlanService _powerService;
        private readonly NetworkOptimizer _networkOptimizer;
        private readonly BlueStacksOptimizer _blueStacksOptimizer;
        private readonly SystemTweaksService _systemTweaks;
        private readonly GameSpecificTunerService _gameTuner;

        private GameProfile _activeProfile;
        private Process _activeProcess;
        private int _activeProcessId, _isTickRunning, _isDisposed, _idleTrimCounter;
        private DateTime _preArmedSinceUtc = DateTime.MinValue;
        private string _preArmedOptimizedProfileId;
        private bool _didStartupTrim;

        public event Action<GameProfile> GameStarted, GameExited;
        public event Action<SystemTelemetry> TelemetryUpdated;
        public event Action<string> LogMessage;

        public List<GameProfile> Profiles { get { return _profiles; } }
        public OptimizationSettings Settings { get { return _settings; } }
        public TimerResolutionEngine TimerEngine { get { return _timerEngine; } }
        public PriorityAffinityEngine PriorityEngine { get { return _priorityEngine; } }
        public MemoryPurgeService MemoryService { get { return _memoryService; } }
        public PowerPlanService PowerService { get { return _powerService; } }
        public NetworkOptimizer NetworkService { get { return _networkOptimizer; } }
        public BlueStacksOptimizer BlueStacksService { get { return _blueStacksOptimizer; } }
        public SystemTweaksService SystemTweaks { get { return _systemTweaks; } }
        public GameSpecificTunerService GameTuner { get { return _gameTuner; } }
        public GameProfile ActiveProfile { get { return _activeProfile; } }
        public Process ActiveProcess { get { return _activeProcess; } }

        public ProcessMonitorService()
        {
            _profiles = GameProfile.GetDefaultProfiles();
            _settings = OptimizationSettings.Load();
            _timerEngine = new TimerResolutionEngine();
            _priorityEngine = new PriorityAffinityEngine();
            _memoryService = new MemoryPurgeService();
            _powerService = new PowerPlanService();
            _networkOptimizer = new NetworkOptimizer();
            _blueStacksOptimizer = new BlueStacksOptimizer();
            _systemTweaks = new SystemTweaksService();
            _gameTuner = new GameSpecificTunerService(_blueStacksOptimizer, _timerEngine, _systemTweaks, _memoryService, _networkOptimizer);

            LoadSavedCustomProfiles();
            GetCpuUsageFast();
            _monitorTimer = new Timer(OnMonitorTick, null, 1000, 2500);
        }

        public void AddCustomProfile(string name, string processName, string category) { AddAndPersistCustomProfile(name, processName, category); }

        private void OnMonitorTick(object state)
        {
            if (Volatile.Read(ref _isDisposed) != 0 || Interlocked.CompareExchange(ref _isTickRunning, 1, 0) != 0) return;
            try
            {
                GameProfile activeProfile; Process activeProcess; int activePid; DateTime preArmedSince;
                lock (_stateLock) { activeProfile = _activeProfile; activeProcess = _activeProcess; activePid = _activeProcessId; preArmedSince = _preArmedSinceUtc; }

                bool stateChanged = false;
                if (activeProfile != null)
                {
                    if (activeProcess != null)
                    {
                        bool alive = false;
                        try { alive = !activeProcess.HasExited; }
                        catch (System.ComponentModel.Win32Exception)
                        {
                            if (activePid > 0)
                                try { using (var chk = Process.GetProcessById(activePid)) alive = chk != null; }
                                catch (ArgumentException) { alive = false; }
                                catch (Exception ex) { Debug.WriteLine(ex.Message); alive = true; }
                        }
                        catch (Exception ex) { Debug.WriteLine(ex.Message); }
                        if (!alive) { HandleGameExited(activeProfile); stateChanged = true; }
                    }
                    else if (preArmedSince != DateTime.MinValue && (DateTime.UtcNow - preArmedSince).TotalMinutes >= 5.0)
                    { HandleGameExited(activeProfile); stateChanged = true; }
                    else
                    {
                        Process launched;
                        if (TryFindRunningProcessForProfile(activeProfile, out launched)) { HandleGameStarted(activeProfile, launched); stateChanged = true; }
                    }
                }
                else if (_settings.AutoOptimizeOnGameLaunch)
                {
                    GameProfile matched; Process matchedProc;
                    if (TryFindAnyRunningProfile(out matched, out matchedProc)) { HandleGameStarted(matched, matchedProc); stateChanged = true; }
                }

                bool isIdle = activeProfile == null;
                if (stateChanged) lock (_stateLock) isIdle = _activeProfile == null;
                if (isIdle)
                {
                    _idleTrimCounter++;
                    bool initTrim = !_didStartupTrim && _idleTrimCounter >= 2;
                    if (initTrim || _idleTrimCounter >= 12)
                    {
                        _idleTrimCounter = 0;
                        if (initTrim || MemoryPurgeService.GetCurrentProcessWorkingSetBytes() > IdleTrimThresholdBytes) { _didStartupTrim = true; _memoryService.TrimSelfMemory(); }
                    }
                }
                else _idleTrimCounter = 0;

                CollectTelemetry();
            }
            catch (Exception ex) { Debug.WriteLine("[ProcessMonitor] Tick: " + ex.Message); }
            finally { Interlocked.Exchange(ref _isTickRunning, 0); }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) != 0) return;
            try { using (var done = new ManualResetEvent(false)) if (_monitorTimer.Dispose(done)) done.WaitOne(500); }
            catch (Exception ex) { Debug.WriteLine(ex.Message); try { _monitorTimer.Dispose(); } catch (Exception ex2) { Debug.WriteLine(ex2.Message); } }

            Process activeProc; lock (_stateLock) activeProc = _activeProcess;
            if (activeProc != null) try { _priorityEngine.RestoreGameProcess(activeProc); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
            RestoreAllDefaults();
            if (_settings != null && _settings.EnableAudioStabilization) _priorityEngine.RestoreAudioEnginePriority();
            try { _powerService.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
            try { _timerEngine.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }
    }
}
