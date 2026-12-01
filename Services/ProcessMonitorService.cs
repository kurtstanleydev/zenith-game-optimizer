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
        private const long IdleTrimThresholdBytes = 12L * 1024 * 1024; // 12 MB target working-set ceiling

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

        private GameProfile _activeProfile = null;
        private Process _activeProcess = null;
        private int _activeProcessId = 0;
        private int _isTickRunning = 0;
        private DateTime _preArmedSinceUtc = DateTime.MinValue;
        private string _preArmedOptimizedProfileId = null;
        private int _isDisposed = 0;
        private int _idleTrimCounter = 0;
        private bool _didStartupTrim = false;

        public event Action<GameProfile> GameStarted;
        public event Action<GameProfile> GameExited;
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

            // Seed CPU delta baseline
            GetCpuUsageFast();

            // Run ultra-lightweight monitoring loop every 2500ms
            _monitorTimer = new Timer(OnMonitorTick, null, 1000, 2500);
        }

        public void AddCustomProfile(string name, string processName, string category)
        {
            AddAndPersistCustomProfile(name, processName, category);
        }

        private void OnMonitorTick(object state)
        {
            if (Volatile.Read(ref _isDisposed) != 0 || Interlocked.CompareExchange(ref _isTickRunning, 1, 0) != 0)
                return;

            try
            {
                GameProfile activeProfile;
                Process activeProcess;
                int activePid;
                DateTime preArmedSince;

                lock (_stateLock)
                {
                    activeProfile = _activeProfile;
                    activeProcess = _activeProcess;
                    activePid = _activeProcessId;
                    preArmedSince = _preArmedSinceUtc;
                }

                bool stateChanged = false;

                // 1. Check active process exit or pre-armed game launch
                if (activeProfile != null)
                {
                    if (activeProcess != null)
                    {
                        bool stillRunning = false;
                        try { stillRunning = !activeProcess.HasExited; }
                        catch (System.ComponentModel.Win32Exception)
                        {
                            if (activePid > 0)
                            {
                                try
                                {
                                    using (Process check = Process.GetProcessById(activePid))
                                        stillRunning = (check != null);
                                }
                                catch (ArgumentException) { stillRunning = false; }
                                catch (Exception exPid)
                                {
                                    Debug.WriteLine("[ProcessMonitor] PID liveness check error: " + exPid.Message);
                                    stillRunning = true;
                                }
                            }
                        }
                        catch (Exception ex) { Debug.WriteLine("[ProcessMonitor] HasExited check error: " + ex.Message); }

                        if (!stillRunning) { HandleGameExited(activeProfile); stateChanged = true; }
                    }
                    else
                    {
                        if (preArmedSince != DateTime.MinValue && (DateTime.UtcNow - preArmedSince).TotalMinutes >= 5.0)
                        {
                            HandleGameExited(activeProfile);
                            stateChanged = true;
                        }
                        else
                        {
                            Process launchedProc;
                            if (TryFindRunningProcessForProfile(activeProfile, out launchedProc))
                            {
                                HandleGameStarted(activeProfile, launchedProc);
                                stateChanged = true;
                            }
                        }
                    }
                }
                else if (_settings.AutoOptimizeOnGameLaunch)
                {
                    // 2. Single native Toolhelp32 snapshot scan (zero idle Process[] allocations)
                    GameProfile matchedProfile;
                    Process matchedProc;
                    if (TryFindAnyRunningProfile(out matchedProfile, out matchedProc))
                    {
                        HandleGameStarted(matchedProfile, matchedProc);
                        stateChanged = true;
                    }
                }

                // 3. Adaptive idle working-set trim (only triggers when working set > 12 MB or once after startup)
                bool isIdle = (activeProfile == null);
                if (stateChanged)
                {
                    lock (_stateLock) { isIdle = (_activeProfile == null); }
                }

                if (isIdle)
                {
                    _idleTrimCounter++;
                    bool needInitialTrim = !_didStartupTrim && _idleTrimCounter >= 2;
                    bool periodicCheck = _idleTrimCounter >= 12;

                    if (needInitialTrim || periodicCheck)
                    {
                        _idleTrimCounter = 0;
                        if (needInitialTrim || MemoryPurgeService.GetCurrentProcessWorkingSetBytes() > IdleTrimThresholdBytes)
                        {
                            _didStartupTrim = true;
                            _memoryService.TrimSelfMemory();
                        }
                    }
                }
                else
                {
                    _idleTrimCounter = 0;
                }

                // 4. Collect EMA-smoothed telemetry with minimal allocations
                CollectTelemetry();
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[ProcessMonitor] OnMonitorTick error: " + ex.Message);
            }
            finally
            {
                Interlocked.Exchange(ref _isTickRunning, 0);
            }
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _isDisposed, 1) != 0) return;

            try
            {
                using (var timerDone = new ManualResetEvent(false))
                {
                    if (_monitorTimer.Dispose(timerDone)) timerDone.WaitOne(500);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[ProcessMonitor] Monitor timer dispose error: " + ex.Message);
                try { _monitorTimer.Dispose(); }
                catch (Exception ex2) { Debug.WriteLine("[ProcessMonitor] Monitor timer fallback dispose error: " + ex2.Message); }
            }

            // Restore active game's original priority/affinity BEFORE RestoreAllDefaults disposes the Process handle
            Process activeProcToRestore;
            lock (_stateLock) { activeProcToRestore = _activeProcess; }
            if (activeProcToRestore != null)
            {
                try { _priorityEngine.RestoreGameProcess(activeProcToRestore); }
                catch (Exception ex) { Debug.WriteLine("[ProcessMonitor] Restore active process error: " + ex.Message); }
            }

            RestoreAllDefaults();

            if (_settings != null && _settings.EnableAudioStabilization) _priorityEngine.RestoreAudioEnginePriority();

            try { _powerService.Dispose(); }
            catch (Exception ex) { Debug.WriteLine("[ProcessMonitor] Power service dispose error: " + ex.Message); }

            try { _timerEngine.Dispose(); }
            catch (Exception ex) { Debug.WriteLine("[ProcessMonitor] Timer engine dispose error: " + ex.Message); }
        }
    }
}
