using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZenithOptimizer.Models;
using ZenithOptimizer.Services;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        public static readonly string AppVersion = GetAppVersion();
        private readonly ProcessMonitorService _monitorService;
        private System.Windows.Forms.NotifyIcon _notifyIcon;
        private System.Windows.Forms.MenuItem _trayCoolerMenuItem;
        private bool _isExplicitExit = false;
        private readonly Dictionary<string, bool> _toolActiveStates = new Dictionary<string, bool>();
        private Action<bool> _fpsLockStateHandler;

        private bool _isDarkMode = true; // Default Obsidian Dark Mode
        private bool _isLoadingSettings = false;

        private static string GetAppVersion() { Version v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version; return v != null ? ("v" + v.Major + "." + v.Minor + "." + v.Build) : "v3.2.0"; }

        public MainWindow()
        {
            InitializeComponent();
            Title = "Zenith Game Optimizer " + AppVersion;
            TxtBrandVersion.Text = "OPTIMIZER · " + AppVersion;
            TxtFooterVersion.Text = "Zenith " + AppVersion + " · Win32 Native";

            _monitorService = new ProcessMonitorService();

            // Wire service events
            _monitorService.TelemetryUpdated += OnTelemetryUpdated;
            _monitorService.GameStarted += OnGameStarted;
            _monitorService.GameExited += OnGameExited;
            _monitorService.LogMessage += OnLogMessage;

            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
            StateChanged += MainWindow_StateChanged;
            PreviewKeyDown += MainWindow_PreviewKeyDown;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            _monitorService.LoadSavedCustomProfiles();
            UpdateInitialStates();
            PopulateGameProfiles();
            RefreshInstalledGamesAsync(false, false);

            // Defer WinForms/GDI+ tray icon creation and initial log appends past first WPF render
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate
            {
                if (_notifyIcon == null)
                {
                    InitializeTrayIcon();
                }
                if (TxtEventLog != null)
                {
                    string t = DateTime.Now.ToString("HH:mm:ss");
                    TxtEventLog.AppendText(string.Format(
                        "[{0}] Zenith Game Optimizer engine initialized.\r\n" +
                        "[{0}] High-precision timer engine ready (0.500 ms target resolution).\r\n" +
                        "[{0}] Adaptive scheduling: BlueStacks VM hypervisor safety active (unrestricted cores, AboveNormal priority).\r\n" +
                        "[{0}] Audio Stutter Shield active: audiodg.exe protected from teamfight frame drops.\r\n", t));
                }
            }));

            // Offload all startup disk, registry, WMI, and persistent OS tweak I/O off the UI thread
            bool enableAudio = _monitorService.Settings.EnableAudioStabilization;
            bool disableDvr = _monitorService.Settings.DisableGameDVR;
            bool enableGpuPrio = _monitorService.Settings.EnableGpuPriority;
            bool enableThermalGuard = _monitorService.Settings.EnableLaptopThermalGuard;

            System.Threading.Tasks.Task.Run(delegate
            {
                try
                {
                    GameSpecificTunerService.ProtectUserKeymaps();

                    bool isNetOptimized = _monitorService.NetworkService.IsOptimized();
                    string bsStatus = _monitorService.BlueStacksService.AnalyzeConfiguration();
                    string cpuName = _monitorService.SystemTweaks.GetCpuName();
                    string gpuName = _monitorService.SystemTweaks.GetGpuName();
                    bool gameModeOn = _monitorService.SystemTweaks.IsWindowsGameModeEnabled();
                    bool gameDvrOff = _monitorService.SystemTweaks.IsGameDvrDisabled();

                    if (enableAudio)
                    {
                        _monitorService.SystemTweaks.StabilizeAudioEngine();
                    }
                    if (disableDvr)
                    {
                        string dvrMsg;
                        _monitorService.SystemTweaks.SetGameDvrDisabled(true, out dvrMsg);
                    }
                    if (enableGpuPrio)
                    {
                        string mmcssMsg;
                        _monitorService.SystemTweaks.SetMmcssGamingPriority(true, out mmcssMsg);
                    }
                    if (enableThermalGuard)
                    {
                        string coolerMsg;
                        _monitorService.PowerService.EnableLaptopThermalGuard(out coolerMsg);
                    }

                    if (Dispatcher != null && !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                    {
                        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate
                        {
                            TxtNetworkStatus.Text = isNetOptimized
                                ? "Status: Low-latency network profile currently ACTIVE."
                                : "Status: Windows default network settings active.";
                            TxtBsConfigStatus.Text = bsStatus;
                            TxtDetectedCpu.Text = cpuName;
                            TxtDetectedGpu.Text = gpuName;
                            TxtGameModeState.Text = gameModeOn ? "Active (Stock Latency Reduction)" : "Standard";
                            TxtGameDvrState.Text = gameDvrOff ? "Disabled (GPU Bandwidth Saved)" : "Active";
                            Log("Hardware detected: " + cpuName + " | " + gpuName);
                        }));
                    }
                }
                catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine("[MainWindow.Loaded.Bg] " + exDiag.Message); }

                // Ensure Roblox Zero-Drawback Performance Suite is configured by default
                try
                {
                    string robloxDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");
                    if (Directory.Exists(robloxDir))
                    {
                        string msg;
                        var rbxTuner = new Services.Tuners.RobloxTuner();
                        rbxTuner.ApplyRobloxZeroDrawbackPerformanceSuite(out msg);
                    }
                }
                catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
            });

            // Trim initial JIT and startup allocations to keep working set ultralight
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => _monitorService.MemoryService.TrimSelfMemory()));

            // Schedule post-render purge once DirectX visual buffers and assemblies are fully settled (T+2s)
            System.Threading.Tasks.Task.Delay(2000).ContinueWith(_ =>
            {
                if (Dispatcher != null && !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                {
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => _monitorService.MemoryService.TrimSelfMemory()));
                }
            });
        }

        private void UpdateInitialStates()
        {
            _isLoadingSettings = true;
            try
            {
                ChkAutoOptimize.IsChecked = _monitorService.Settings.AutoOptimizeOnGameLaunch;
                ChkTweakTimer.IsChecked = _monitorService.Settings.EnableHighPrecisionTimer;
                ChkAudioStabilization.IsChecked = _monitorService.Settings.EnableAudioStabilization;
                ChkTweakPCores.IsChecked = _monitorService.Settings.EnablePCoreAffinity;
                ChkTweakPriority.IsChecked = _monitorService.Settings.EnableHighPriority;
                ChkGpuPriority.IsChecked = _monitorService.Settings.EnableGpuPriority;
                ChkTweakThrottle.IsChecked = _monitorService.Settings.EnableBackgroundThrottling;
                ChkDisableGameDvr.IsChecked = _monitorService.Settings.DisableGameDVR;
                ChkAutoPurge.IsChecked = _monitorService.Settings.EnableAutoStandbyPurge;
                ChkPowerPlan.IsChecked = _monitorService.Settings.EnablePowerPlanSwitching;
                if (ChkLaptopCooler != null)
                {
                    ChkLaptopCooler.IsChecked = _monitorService.Settings.EnableLaptopThermalGuard;
                }
                if (_trayCoolerMenuItem != null)
                {
                    _trayCoolerMenuItem.Checked = _monitorService.Settings.EnableLaptopThermalGuard;
                }

                if (_monitorService.Settings.IsFpsMeterEnabled)
                {
                    ZenithOptimizer.UI.FpsMeterOverlay.Instance.Show();
                }
                else
                {
                    Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate
                    {
                        ZenithOptimizer.UI.FpsMeterOverlay.Instance.Initialize();
                    }));
                }

                // Restore Tool Active States from Settings
                if (_monitorService.Settings.ToolActiveStates != null)
                {
                    foreach (var kvp in _monitorService.Settings.ToolActiveStates)
                    {
                        _toolActiveStates[kvp.Key] = kvp.Value;
                    }
                }

                // Restore Theme from Settings
                if (!string.IsNullOrEmpty(_monitorService.Settings.Theme))
                {
                    bool shouldBeDark = _monitorService.Settings.Theme.Equals("Dark", StringComparison.OrdinalIgnoreCase);
                    if (shouldBeDark != _isDarkMode)
                    {
                        SetThemeMode(shouldBeDark, false);
                    }
                }
                if (BtnToggleFpsOverlay != null)
                {
                    bool overlayVisible = _monitorService.Settings.IsFpsMeterEnabled && ZenithOptimizer.UI.FpsMeterOverlay.Instance.IsVisible;
                    BtnToggleFpsOverlay.Content = overlayVisible ? "FPS Overlay · On" : "FPS Overlay";
                }
                SyncActionButtonVisuals();
            }
            finally
            {
                _isLoadingSettings = false;
            }
        }

        private void AnimateViewIn(FrameworkElement view)
        {
            if (view == null) return;
            view.Visibility = Visibility.Visible;

            var translateTransform = view.RenderTransform as TranslateTransform;
            if (translateTransform == null)
            {
                translateTransform = new TranslateTransform();
                view.RenderTransform = translateTransform;
            }

            translateTransform.Y = 14;
            view.Opacity = 0.2;

            var animY = new DoubleAnimation(14, 0, new Duration(TimeSpan.FromMilliseconds(220)))
            {
                EasingFunction = SharedEaseOut
            };
            var animOpacity = new DoubleAnimation(0.2, 1.0, new Duration(TimeSpan.FromMilliseconds(200)))
            {
                EasingFunction = SharedEaseOut
            };

            translateTransform.BeginAnimation(TranslateTransform.YProperty, animY);
            view.BeginAnimation(UIElement.OpacityProperty, animOpacity);
        }

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            System.Windows.Controls.RadioButton rb = sender as System.Windows.Controls.RadioButton;
            if (rb == null) return;

            string tab = rb.Tag as string;

            FrameworkElement targetView = null;
            if (tab == "Games" || tab == "Dashboard") targetView = ViewGames;
            else if (tab == "Latency") targetView = ViewLatency;
            else if (tab == "Memory") targetView = ViewMemory;
            else if (tab == "Network") targetView = ViewNetwork;
            else if (tab == "BlueStacks") targetView = ViewBlueStacks;
            else if (tab == "Logs") targetView = ViewLogs;

            FrameworkElement[] allViews = new FrameworkElement[] { ViewGames, ViewLatency, ViewMemory, ViewNetwork, ViewBlueStacks, ViewLogs };
            foreach (var v in allViews)
            {
                if (v != null && v != targetView)
                {
                    v.Visibility = Visibility.Collapsed;
                }
            }

            bool isLogsTab = tab == "Logs";
            if (MainScrollViewer != null)
            {
                MainScrollViewer.Visibility = isLogsTab ? Visibility.Collapsed : Visibility.Visible;
            }

            if (targetView != null)
            {
                if (!isLogsTab && MainScrollViewer != null)
                {
                    MainScrollViewer.ScrollToTop();
                }
                AnimateViewIn(targetView);
            }
        }

        private void MainScrollViewer_PreviewMouseWheel(object sender, System.Windows.Input.MouseWheelEventArgs e)
        {
            ScrollViewer scv = sender as ScrollViewer;
            if (scv == null) return;

            // If mouse is over a scrollable TextBox or child ScrollViewer, let the child handle scrolling!
            DependencyObject dep = e.OriginalSource as DependencyObject;
            while (dep != null && dep != scv)
            {
                if (dep is TextBox || dep is ComboBox)
                {
                    return;
                }
                dep = VisualTreeHelper.GetParent(dep);
            }

            // Dampen mouse wheel delta for silky-smooth, controlled scrolling
            double scrollDelta = -e.Delta * 0.35;
            double newOffset = scv.VerticalOffset + scrollDelta;

            if (newOffset < 0) newOffset = 0;
            if (newOffset > scv.ScrollableHeight) newOffset = scv.ScrollableHeight;

            scv.ScrollToVerticalOffset(newOffset);
            e.Handled = true;
        }

        private void BtnGoToProfiles_Click(object sender, RoutedEventArgs e)
        {
            NavGames.IsChecked = true;
        }

        private void Option_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoadingSettings || _monitorService == null || _monitorService.Settings == null) return;

            bool prevAudio = _monitorService.Settings.EnableAudioStabilization;
            bool prevDvr = _monitorService.Settings.DisableGameDVR;
            bool prevGpuPrio = _monitorService.Settings.EnableGpuPriority;
            bool prevTimer = _monitorService.Settings.EnableHighPrecisionTimer;

            _monitorService.Settings.AutoOptimizeOnGameLaunch = ChkAutoOptimize.IsChecked == true;
            _monitorService.Settings.EnableHighPrecisionTimer = ChkTweakTimer.IsChecked == true;
            _monitorService.Settings.EnableAudioStabilization = ChkAudioStabilization.IsChecked == true;
            _monitorService.Settings.EnablePCoreAffinity = ChkTweakPCores.IsChecked == true;
            _monitorService.Settings.EnableHighPriority = ChkTweakPriority.IsChecked == true;
            _monitorService.Settings.EnableGpuPriority = ChkGpuPriority.IsChecked == true;
            _monitorService.Settings.EnableBackgroundThrottling = ChkTweakThrottle.IsChecked == true;
            _monitorService.Settings.DisableGameDVR = ChkDisableGameDvr.IsChecked == true;
            _monitorService.Settings.EnableAutoStandbyPurge = ChkAutoPurge.IsChecked == true;
            _monitorService.Settings.EnablePowerPlanSwitching = ChkPowerPlan.IsChecked == true;

            if (ChkLaptopCooler != null)
            {
                bool prevCooler = _monitorService.Settings.EnableLaptopThermalGuard;
                _monitorService.Settings.EnableLaptopThermalGuard = ChkLaptopCooler.IsChecked == true;
                if (_trayCoolerMenuItem != null)
                {
                    _trayCoolerMenuItem.Checked = _monitorService.Settings.EnableLaptopThermalGuard;
                }
                if (prevCooler != _monitorService.Settings.EnableLaptopThermalGuard)
                {
                    bool enableCooler = _monitorService.Settings.EnableLaptopThermalGuard;
                    System.Threading.Tasks.Task.Run(delegate
                    {
                        string coolerMsg;
                        if (enableCooler)
                        {
                            _monitorService.PowerService.EnableLaptopThermalGuard(out coolerMsg);
                        }
                        else
                        {
                            _monitorService.PowerService.RestoreLaptopThermalGuard(out coolerMsg);
                        }
                        Log(coolerMsg);
                    });
                }
            }

            if (prevTimer != _monitorService.Settings.EnableHighPrecisionTimer)
            {
                if (_monitorService.ActiveProfile != null && _monitorService.Settings.EnableHighPrecisionTimer)
                {
                    _monitorService.TimerEngine.EnableHighResolution();
                }
                else if (!_monitorService.Settings.EnableHighPrecisionTimer)
                {
                    _monitorService.TimerEngine.RestoreResolution();
                }
            }

            // Apply only changed OS registry/process tweaks asynchronously off the UI thread
            bool dvrChanged = prevDvr != _monitorService.Settings.DisableGameDVR;
            bool gpuPrioChanged = prevGpuPrio != _monitorService.Settings.EnableGpuPriority;
            bool audioChanged = !prevAudio && _monitorService.Settings.EnableAudioStabilization;
            bool newDvr = _monitorService.Settings.DisableGameDVR;
            bool newGpuPrio = _monitorService.Settings.EnableGpuPriority;

            System.Threading.Tasks.Task.Run(delegate
            {
                try
                {
                    if (dvrChanged)
                    {
                        string dvrMsg;
                        _monitorService.SystemTweaks.SetGameDvrDisabled(newDvr, out dvrMsg);
                    }
                    if (gpuPrioChanged)
                    {
                        string mmcssMsg;
                        _monitorService.SystemTweaks.SetMmcssGamingPriority(newGpuPrio, out mmcssMsg);
                    }
                    if (audioChanged)
                    {
                        _monitorService.SystemTweaks.StabilizeAudioEngine();
                    }
                    _monitorService.Settings.Save();
                }
                catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine("[MainWindow.OptionChanged] " + exDiag.Message); }
            });
        }

        private void BtnToggleFpsOverlay_Click(object sender, RoutedEventArgs e)
        {
            ZenithOptimizer.UI.FpsMeterOverlay.Instance.Toggle();
            bool on = ZenithOptimizer.UI.FpsMeterOverlay.Instance.IsVisible;
            if (BtnToggleFpsOverlay != null)
            {
                BtnToggleFpsOverlay.Content = on ? "FPS Overlay · On" : "FPS Overlay";
            }
            string msg = on 
                ? "On-Screen FPS Meter Active [F10] • [Ctrl+F10] to Reposition" 
                : "On-Screen FPS Meter Closed [F10]";
            Log(msg);
            ShowNotificationBanner(on ? "FPS Meter Active [F10]" : "FPS Meter Closed", "emerald");
        }

        private void BtnPurgeRam_Click(object sender, RoutedEventArgs e)
        {
            long freedBytes = _monitorService.MemoryService.PurgeSafeBackgroundMemory();
            double freedMb = Math.Round((double)freedBytes / (1024 * 1024), 1);
            string statusMsg = freedMb > 0
                ? string.Format("Safely trimmed {0:0.0} MB from idle background apps without touching active games.", freedMb)
                : "Memory already optimal (0 MB trimmed; active games and graphics surfaces protected).";
            TxtPurgeStatus.Text = statusMsg;
            Log(statusMsg);
            ShowNotificationBanner(freedMb > 0 ? string.Format("Trimmed {0:0.0} MB idle RAM", freedMb) : "Memory optimal (0 MB trimmed)", "emerald");
        }

        private void BtnRestoreDefaults_Click(object sender, RoutedEventArgs e)
        {
            MessageBoxResult result = MessageBox.Show(
                "This will revert all system power schemes, network registry settings, timer resolutions, and process priorities back to standard Windows factory defaults.\n\nContinue?",
                "Restore Windows Defaults",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _monitorService.RestoreAllDefaults();
                UpdateInitialStates();
                ResetActionButtonsAndToolVisuals();
                Log("User triggered full default restoration. All settings reset to stock Windows.");
                ShowNotificationBanner("All Windows system defaults restored", "cooling");
                UpdateEnginePulseBadge("Stock Defaults Restored", Color.FromRgb(148, 163, 184));
            }
        }

        private void BtnApplyNetwork_Click(object sender, RoutedEventArgs e)
        {
            string message;
            bool success = _monitorService.NetworkService.ApplyNetworkOptimizations(out message);
            TxtNetworkStatus.Text = message;
            Log(message);
            ShowNotificationBanner(message, success ? "emerald" : "warning");
        }

        private void BtnRestoreNetwork_Click(object sender, RoutedEventArgs e)
        {
            string message;
            bool success = _monitorService.NetworkService.RestoreDefaultNetworkSettings(out message);
            TxtNetworkStatus.Text = message;
            Log(message);
            ShowNotificationBanner(message, "cooling");
        }

        private void BtnOptimizeBlueStacks_Click(object sender, RoutedEventArgs e)
        {
            string message;
            bool success = _monitorService.BlueStacksService.OptimizeForMobileLegends(out message);
            TxtBsConfigStatus.Text = message;
            Log(message);
            ShowNotificationBanner(message, success ? "emerald" : "warning");
        }

        private void BtnRestoreBlueStacks_Click(object sender, RoutedEventArgs e)
        {
            string message;
            bool success = _monitorService.BlueStacksService.RestoreConfig(out message);
            TxtBsConfigStatus.Text = message;
            Log(message);
            ShowNotificationBanner(message, "cooling");
        }
    }
}