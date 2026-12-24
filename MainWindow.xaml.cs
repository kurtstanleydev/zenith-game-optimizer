using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ZenithOptimizer.Services;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        public static readonly string AppVersion = GetAppVersion();
        private readonly ProcessMonitorService _monitorService;
        private System.Windows.Forms.NotifyIcon _notifyIcon;
        private System.Windows.Forms.MenuItem _trayCoolerMenuItem;
        private bool _isExplicitExit, _isDarkMode = true, _isLoadingSettings;
        private readonly Dictionary<string, bool> _toolActiveStates = new Dictionary<string, bool>();
        private Action<bool> _fpsLockStateHandler;

        private static string GetAppVersion()
        {
            Version v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            return v != null ? ("v" + v.Major + "." + v.Minor + "." + v.Build) : "v3.4.0";
        }

        public MainWindow()
        {
            InitializeComponent();
            Title = "Zenith Game Optimizer " + AppVersion;
            TxtBrandVersion.Text = "OPTIMIZER · " + AppVersion;
            TxtFooterVersion.Text = "Zenith " + AppVersion + " · Win32 Native";

            _monitorService = new ProcessMonitorService();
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
            UpdateInitialStates();
            PopulateGameProfiles();
            RefreshInstalledGamesAsync(false, false);

            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
            {
                if (_notifyIcon == null) InitializeTrayIcon();
                if (TxtEventLog != null)
                {
                    string t = DateTime.Now.ToString("HH:mm:ss");
                    TxtEventLog.AppendText(string.Format(
                        "[{0}] Zenith Game Optimizer initialized · 0.500 ms timer & Audio Stutter Shield ready.\r\n", t));
                }
            }));

            var s = _monitorService.Settings;
            bool enableAudio = s.EnableAudioStabilization, disableDvr = s.DisableGameDVR, enableGpuPrio = s.EnableGpuPriority, enableThermal = s.EnableLaptopThermalGuard;

            Task.Run(delegate
            {
                try
                {
                    GameSpecificTunerService.ProtectUserKeymaps();
                    bool netOpt = _monitorService.NetworkService.IsOptimized();
                    string bsStatus = _monitorService.BlueStacksService.AnalyzeConfiguration();
                    string cpu = _monitorService.SystemTweaks.GetCpuName(), gpu = _monitorService.SystemTweaks.GetGpuName();
                    bool gm = _monitorService.SystemTweaks.IsWindowsGameModeEnabled(), dvr = _monitorService.SystemTweaks.IsGameDvrDisabled();

                    string m;
                    if (enableAudio) _monitorService.SystemTweaks.StabilizeAudioEngine();
                    if (disableDvr) _monitorService.SystemTweaks.SetGameDvrDisabled(true, out m);
                    if (enableGpuPrio) _monitorService.SystemTweaks.SetMmcssGamingPriority(true, out m);
                    if (enableThermal) _monitorService.PowerService.EnableLaptopThermalGuard(out m);

                    if (Dispatcher != null && !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                    {
                        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
                        {
                            TxtNetworkStatus.Text = netOpt ? "Status: Low-latency network profile ACTIVE." : "Status: Windows default network settings active.";
                            TxtBsConfigStatus.Text = bsStatus; TxtDetectedCpu.Text = cpu; TxtDetectedGpu.Text = gpu;
                            TxtGameModeState.Text = gm ? "Active (Stock Latency Reduction)" : "Standard";
                            TxtGameDvrState.Text = dvr ? "Disabled (GPU Bandwidth Saved)" : "Active";
                            Log("Hardware detected: " + cpu + " | " + gpu);
                        }));
                    }
                }
                catch (Exception ex) { Debug.WriteLine("[MainWindow.Loaded.Bg] " + ex.Message); }

                try
                {
                    string robloxDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox");
                    if (Directory.Exists(robloxDir) && !_monitorService.GameTuner.IsRobloxZeroDrawbackPerformanceSuiteActive())
                    {
                        string msg; _monitorService.GameTuner.Roblox.ApplyRobloxZeroDrawbackPerformanceSuite(out msg);
                    }
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
            });

            Task.Delay(2500).ContinueWith(_ => _monitorService.MemoryService.TrimSelfMemory());
        }

        private void UpdateInitialStates()
        {
            _isLoadingSettings = true;
            try
            {
                var s = _monitorService.Settings;
                ChkAutoOptimize.IsChecked = s.AutoOptimizeOnGameLaunch;
                ChkTweakTimer.IsChecked = s.EnableHighPrecisionTimer;
                ChkAudioStabilization.IsChecked = s.EnableAudioStabilization;
                ChkTweakPCores.IsChecked = s.EnablePCoreAffinity;
                ChkTweakPriority.IsChecked = s.EnableHighPriority;
                ChkGpuPriority.IsChecked = s.EnableGpuPriority;
                ChkTweakThrottle.IsChecked = s.EnableBackgroundThrottling;
                ChkDisableGameDvr.IsChecked = s.DisableGameDVR;
                ChkAutoPurge.IsChecked = s.EnableAutoStandbyPurge;
                ChkPowerPlan.IsChecked = s.EnablePowerPlanSwitching;
                if (ChkLaptopCooler != null) ChkLaptopCooler.IsChecked = s.EnableLaptopThermalGuard;
                if (_trayCoolerMenuItem != null) _trayCoolerMenuItem.Checked = s.EnableLaptopThermalGuard;

                if (s.IsFpsMeterEnabled) UI.FpsMeterOverlay.Instance.Show();
                else Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(UI.FpsMeterOverlay.Instance.Initialize));

                if (s.ToolActiveStates != null) foreach (var kvp in s.ToolActiveStates) _toolActiveStates[kvp.Key] = kvp.Value;
                if (!string.IsNullOrEmpty(s.Theme))
                {
                    bool dark = s.Theme.Equals("Dark", StringComparison.OrdinalIgnoreCase);
                    if (dark != _isDarkMode) SetThemeMode(dark, false);
                }
                if (BtnToggleFpsOverlay != null)
                    BtnToggleFpsOverlay.Content = (s.IsFpsMeterEnabled && UI.FpsMeterOverlay.Instance.IsVisible) ? "FPS Overlay · On" : "FPS Overlay";
                SyncActionButtonVisuals();
            }
            finally { _isLoadingSettings = false; }
        }

        private void AnimateViewIn(FrameworkElement view)
        {
            if (view == null) return;
            view.Visibility = Visibility.Visible;
            var tt = view.RenderTransform as TranslateTransform ?? (TranslateTransform)(view.RenderTransform = new TranslateTransform());
            tt.Y = 14; view.Opacity = 0.2;
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, new Duration(TimeSpan.FromMilliseconds(220))) { EasingFunction = SharedEaseOut });
            view.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.2, 1.0, new Duration(TimeSpan.FromMilliseconds(200))) { EasingFunction = SharedEaseOut });
        }

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            var rb = sender as RadioButton;
            if (rb == null) return;
            string tab = rb.Tag as string;
            FrameworkElement target = (tab == "Games" || tab == "Dashboard") ? (FrameworkElement)ViewGames
                : tab == "Latency" ? (FrameworkElement)ViewLatency : tab == "Memory" ? (FrameworkElement)ViewMemory
                : tab == "Network" ? (FrameworkElement)ViewNetwork : tab == "BlueStacks" ? (FrameworkElement)ViewBlueStacks
                : tab == "Logs" ? (FrameworkElement)ViewLogs : null;

            foreach (FrameworkElement v in new FrameworkElement[] { ViewGames, ViewLatency, ViewMemory, ViewNetwork, ViewBlueStacks, ViewLogs })
                if (v != null && v != target) v.Visibility = Visibility.Collapsed;

            bool isLogs = tab == "Logs";
            if (MainScrollViewer != null) MainScrollViewer.Visibility = isLogs ? Visibility.Collapsed : Visibility.Visible;
            if (target != null) { if (!isLogs && MainScrollViewer != null) MainScrollViewer.ScrollToTop(); AnimateViewIn(target); }
        }

        private void MainScrollViewer_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var scv = sender as ScrollViewer;
            if (scv == null) return;
            for (var dep = e.OriginalSource as DependencyObject; dep != null && dep != scv; dep = VisualTreeHelper.GetParent(dep))
                if (dep is TextBox || dep is ComboBox) return;
            scv.ScrollToVerticalOffset(Math.Max(0, Math.Min(scv.ScrollableHeight, scv.VerticalOffset - e.Delta * 0.35)));
            e.Handled = true;
        }

        private void BtnGoToProfiles_Click(object sender, RoutedEventArgs e) { NavGames.IsChecked = true; }

        private void Option_Changed(object sender, RoutedEventArgs e)
        {
            if (_isLoadingSettings || _monitorService == null || _monitorService.Settings == null) return;
            var s = _monitorService.Settings;
            bool prevAudio = s.EnableAudioStabilization, prevDvr = s.DisableGameDVR, prevGpu = s.EnableGpuPriority, prevTimer = s.EnableHighPrecisionTimer;

            s.AutoOptimizeOnGameLaunch = ChkAutoOptimize.IsChecked == true;
            s.EnableHighPrecisionTimer = ChkTweakTimer.IsChecked == true;
            s.EnableAudioStabilization = ChkAudioStabilization.IsChecked == true;
            s.EnablePCoreAffinity = ChkTweakPCores.IsChecked == true;
            s.EnableHighPriority = ChkTweakPriority.IsChecked == true;
            s.EnableGpuPriority = ChkGpuPriority.IsChecked == true;
            s.EnableBackgroundThrottling = ChkTweakThrottle.IsChecked == true;
            s.DisableGameDVR = ChkDisableGameDvr.IsChecked == true;
            s.EnableAutoStandbyPurge = ChkAutoPurge.IsChecked == true;
            s.EnablePowerPlanSwitching = ChkPowerPlan.IsChecked == true;

            if (ChkLaptopCooler != null)
            {
                bool prevCool = s.EnableLaptopThermalGuard;
                s.EnableLaptopThermalGuard = ChkLaptopCooler.IsChecked == true;
                if (_trayCoolerMenuItem != null) _trayCoolerMenuItem.Checked = s.EnableLaptopThermalGuard;
                if (prevCool != s.EnableLaptopThermalGuard)
                {
                    bool en = s.EnableLaptopThermalGuard;
                    Task.Run(delegate { string m; if (en) _monitorService.PowerService.EnableLaptopThermalGuard(out m); else _monitorService.PowerService.RestoreLaptopThermalGuard(out m); Log(m); });
                }
            }

            if (prevTimer != s.EnableHighPrecisionTimer)
            {
                if (_monitorService.ActiveProfile != null && s.EnableHighPrecisionTimer) _monitorService.TimerEngine.EnableHighResolution();
                else if (!s.EnableHighPrecisionTimer) _monitorService.TimerEngine.RestoreResolution();
            }

            bool dvrChg = prevDvr != s.DisableGameDVR, gpuChg = prevGpu != s.EnableGpuPriority, audChg = !prevAudio && s.EnableAudioStabilization;
            bool newDvr = s.DisableGameDVR, newGpu = s.EnableGpuPriority;
            Task.Run(delegate
            {
                try
                {
                    string m;
                    if (dvrChg) _monitorService.SystemTweaks.SetGameDvrDisabled(newDvr, out m);
                    if (gpuChg) _monitorService.SystemTweaks.SetMmcssGamingPriority(newGpu, out m);
                    if (audChg) _monitorService.SystemTweaks.StabilizeAudioEngine();
                    s.Save();
                }
                catch (Exception ex) { Debug.WriteLine("[MainWindow.OptionChanged] " + ex.Message); }
            });
        }

        private void BtnToggleFpsOverlay_Click(object sender, RoutedEventArgs e)
        {
            UI.FpsMeterOverlay.Instance.Toggle();
            bool on = UI.FpsMeterOverlay.Instance.IsVisible;
            if (BtnToggleFpsOverlay != null) BtnToggleFpsOverlay.Content = on ? "FPS Overlay · On" : "FPS Overlay";
            Log(on ? "On-Screen FPS Meter Active [F10] • [Ctrl+F10] to Reposition" : "On-Screen FPS Meter Closed [F10]");
            ShowNotificationBanner(on ? "FPS Meter Active [F10]" : "FPS Meter Closed", "emerald");
        }

        private void BtnPurgeRam_Click(object sender, RoutedEventArgs e)
        {
            double mb = Math.Round((double)_monitorService.MemoryService.PurgeSafeBackgroundMemory() / (1024 * 1024), 1);
            string msg = mb > 0 ? string.Format("Safely trimmed {0:0.0} MB from idle background apps.", mb) : "Memory already optimal (0 MB trimmed; active games protected).";
            TxtPurgeStatus.Text = msg; Log(msg);
            ShowNotificationBanner(mb > 0 ? string.Format("Trimmed {0:0.0} MB idle RAM", mb) : "Memory optimal (0 MB trimmed)", "emerald");
        }

        private void BtnRestoreDefaults_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Revert all power schemes, network settings, timer resolutions, and priorities to Windows defaults?", "Restore Windows Defaults", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            _monitorService.RestoreAllDefaults();
            UpdateInitialStates(); ResetActionButtonsAndToolVisuals();
            Log("All settings reset to stock Windows defaults.");
            ShowNotificationBanner("All Windows system defaults restored", "cooling");
            UpdateEnginePulseBadge("Stock Defaults Restored", Color.FromRgb(148, 163, 184));
        }

        private void BtnApplyNetwork_Click(object sender, RoutedEventArgs e) { string m; bool ok = _monitorService.NetworkService.ApplyNetworkOptimizations(out m); TxtNetworkStatus.Text = m; Log(m); ShowNotificationBanner(m, ok ? "emerald" : "warning"); }
        private void BtnRestoreNetwork_Click(object sender, RoutedEventArgs e) { string m; _monitorService.NetworkService.RestoreDefaultNetworkSettings(out m); TxtNetworkStatus.Text = m; Log(m); ShowNotificationBanner(m, "cooling"); }
        private void BtnOptimizeBlueStacks_Click(object sender, RoutedEventArgs e) { string m; bool ok = _monitorService.BlueStacksService.OptimizeForMobileLegends(out m); TxtBsConfigStatus.Text = m; Log(m); ShowNotificationBanner(m, ok ? "emerald" : "warning"); }
        private void BtnRestoreBlueStacks_Click(object sender, RoutedEventArgs e) { string m; _monitorService.BlueStacksService.RestoreConfig(out m); TxtBsConfigStatus.Text = m; Log(m); ShowNotificationBanner(m, "cooling"); }
    }
}
