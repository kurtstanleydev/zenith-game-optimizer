using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZenithOptimizer.Models;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private System.Windows.Threading.DispatcherTimer _toastTimer;

        public void ShowNotificationBanner(string message, string type = "info")
        {
            try
            {
                TxtFooterStatus.Text = message;
                ToastText.Text = message;

                ToastNotification.Background = FrozenTheme.NotificationBg;
                ToastNotification.BorderBrush = FrozenTheme.NotificationBorder;
                ToastText.Foreground = FrozenTheme.TextPrimary;

                if (ToastDot != null)
                {
                    if (type == "boost" || type == "emerald" || type == "success")
                    {
                        ToastDot.Fill = FrozenTheme.EmeraldBrush;
                    }
                    else if (type == "cooling" || type == "cyan" || type == "blue")
                    {
                        ToastDot.Fill = FrozenTheme.BlueBrush;
                    }
                    else if (type == "warning" || type == "amber")
                    {
                        ToastDot.Fill = FrozenTheme.AmberBrush;
                    }
                    else if (type == "danger" || type == "error")
                    {
                        ToastDot.Fill = FrozenTheme.CrimsonBrush;
                    }
                    else
                    {
                        ToastDot.Fill = FrozenTheme.StatusDotActive;
                    }
                }

                ToastNotification.Visibility = Visibility.Visible;

                var animFade = new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(160)))
                {
                    EasingFunction = SharedEaseOut
                };
                var animSlide = new DoubleAnimation(10.0, 0.0, new Duration(TimeSpan.FromMilliseconds(160)))
                {
                    EasingFunction = SharedEaseOut
                };
                ToastNotification.BeginAnimation(UIElement.OpacityProperty, animFade);
                var tt = ToastNotification.RenderTransform as TranslateTransform;
                if (tt != null)
                {
                    tt.BeginAnimation(TranslateTransform.YProperty, animSlide);
                }

                if (_toastTimer == null)
                {
                    _toastTimer = new System.Windows.Threading.DispatcherTimer();
                    _toastTimer.Interval = TimeSpan.FromSeconds(3.0);
                    _toastTimer.Tick += (s, e) =>
                    {
                        var closeFade = new DoubleAnimation(ToastNotification.Opacity, 0.0, new Duration(TimeSpan.FromMilliseconds(140)))
                        {
                            EasingFunction = SharedEaseIn
                        };
                        closeFade.Completed += (cs, ce) => { ToastNotification.Visibility = Visibility.Collapsed; };
                        ToastNotification.BeginAnimation(UIElement.OpacityProperty, closeFade);
                        _toastTimer.Stop();
                    };
                }
                else
                {
                    _toastTimer.Stop();
                }
                _toastTimer.Start();
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
        }

        private readonly System.Collections.Generic.Dictionary<Color, SolidColorBrush[]> _pulseBrushCache =
            new System.Collections.Generic.Dictionary<Color, SolidColorBrush[]>();

        private string _lastTrayText;
        private int _lastTimerMicros = -1;
        private int _lastCpuTenths = -1;
        private int _lastCoresCount = -1;
        private int _lastRamPctInt = -1;
        private int _lastRamUsedTenths = -1;
        private int _lastRamTotalTenths = -1;
        private double _lastRamBarVal = -1.0;
        private bool? _lastFpsBtnActive;

        private static void SetTextIfChanged(System.Windows.Controls.TextBlock tb, string val)
        {
            if (tb != null && !string.Equals(tb.Text, val, StringComparison.Ordinal))
            {
                tb.Text = val;
            }
        }

        private static void SetBrushIfChanged(System.Windows.Controls.Border border, Brush bg, Brush borderBrush)
        {
            if (border == null) return;
            if (!ReferenceEquals(border.Background, bg)) border.Background = bg;
            if (!ReferenceEquals(border.BorderBrush, borderBrush)) border.BorderBrush = borderBrush;
        }

        public void UpdateEnginePulseBadge(string statusText, Color dotColor)
        {
            try
            {
                SolidColorBrush[] trio;
                if (!_pulseBrushCache.TryGetValue(dotColor, out trio))
                {
                    trio = new SolidColorBrush[]
                    {
                        FrozenTheme.Freeze(new SolidColorBrush(dotColor)),
                        FrozenTheme.Freeze(new SolidColorBrush(Color.FromArgb(26, dotColor.R, dotColor.G, dotColor.B))),
                        FrozenTheme.Freeze(new SolidColorBrush(Color.FromArgb(90, dotColor.R, dotColor.G, dotColor.B)))
                    };
                    _pulseBrushCache[dotColor] = trio;
                }

                SolidColorBrush fgBrush = trio[0];
                SolidColorBrush bgBrush = trio[1];
                SolidColorBrush borderBrush = trio[2];

                if (TxtStatusBadge != null)
                {
                    SetTextIfChanged(TxtStatusBadge, statusText);
                    if (!ReferenceEquals(TxtStatusBadge.Foreground, fgBrush)) TxtStatusBadge.Foreground = fgBrush;
                }
                if (StatusDot != null && !ReferenceEquals(StatusDot.Fill, fgBrush))
                {
                    StatusDot.Fill = fgBrush;
                }
                SetBrushIfChanged(StatusBadgeBorder, bgBrush, borderBrush);
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
        }

        private const int MaxLogLines = 500;
        private const int TrimTargetLines = 400;

        private static string FormatTrayText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "Zenith Game Optimizer";
            return raw.Length <= 63 ? raw : raw.Substring(0, 60) + "...";
        }

        private void OnTelemetryUpdated(SystemTelemetry telem)
        {
            try
            {
                if (Dispatcher == null || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
                    return;

                Dispatcher.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        if (_notifyIcon != null)
                        {
                            try
                            {
                                string trayText = FormatTrayText(telem.IsGameRunning
                                    ? ("Zenith: " + telem.ActiveGameName)
                                    : "Zenith Game Optimizer");
                                if (!string.Equals(_lastTrayText, trayText, StringComparison.Ordinal))
                                {
                                    _lastTrayText = trayText;
                                    _notifyIcon.Text = trayText;
                                }
                            }
                            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                        }

                        if (this.Visibility != Visibility.Visible || this.WindowState == WindowState.Minimized)
                        {
                            return;
                        }

                        int timerMicros = (int)Math.Round(telem.CurrentTimerResolutionMs * 1000.0);
                        if (timerMicros != _lastTimerMicros)
                        {
                            _lastTimerMicros = timerMicros;
                            SetTextIfChanged(TxtTimerRes, string.Format("{0:0.000} ms", telem.CurrentTimerResolutionMs));
                        }

                        int cpuTenths = (int)Math.Round(telem.CpuUsagePercent * 10.0);
                        if (cpuTenths != _lastCpuTenths)
                        {
                            _lastCpuTenths = cpuTenths;
                            SetTextIfChanged(TxtCpuLoad, string.Format("{0:0.0} %", telem.CpuUsagePercent));
                        }

                        if (telem.PhysicalCoreCount != _lastCoresCount)
                        {
                            _lastCoresCount = telem.PhysicalCoreCount;
                            SetTextIfChanged(TxtCpuCores, string.Format("{0} Cores", telem.PhysicalCoreCount));
                        }

                        int ramPctInt = (int)Math.Round(telem.RamUsagePercent);
                        if (ramPctInt != _lastRamPctInt)
                        {
                            _lastRamPctInt = ramPctInt;
                            SetTextIfChanged(TxtRamLoad, string.Format("{0:0} %", telem.RamUsagePercent));
                        }

                        int ramUsedTenths = (int)Math.Round(telem.UsedRamGb * 10.0);
                        int ramTotalTenths = (int)Math.Round(telem.TotalRamGb * 10.0);
                        if (ramUsedTenths != _lastRamUsedTenths || ramTotalTenths != _lastRamTotalTenths)
                        {
                            _lastRamUsedTenths = ramUsedTenths;
                            _lastRamTotalTenths = ramTotalTenths;
                            SetTextIfChanged(TxtRamDetails, string.Format("{0:0.0} / {1:0.0} GB Used", telem.UsedRamGb, telem.TotalRamGb));
                        }

                        if (RamUsageBar != null)
                        {
                            double clampedRam = Math.Max(0, Math.Min(100, telem.RamUsagePercent));
                            if (Math.Abs(clampedRam - _lastRamBarVal) >= 0.5)
                            {
                                _lastRamBarVal = clampedRam;
                                RamUsageBar.Value = clampedRam;
                            }
                        }

                        SetTextIfChanged(TxtPowerPlan, telem.ActivePowerPlanName);

                        bool isCoolingNow = _monitorService.PowerService.IsInstantCooldownActive();
                        if (TxtThermalState != null)
                        {
                            string thermalText = isCoolingNow
                                ? "Cooldown (80%)"
                                : (_monitorService.PowerService.IsLaptopThermalGuardActive() ? "Thermal Guard (99%)" : "Standard");
                            SetTextIfChanged(TxtThermalState, thermalText);
                        }

                        if (BtnToggleFpsOverlay != null)
                        {
                            bool fpsActive = ZenithOptimizer.UI.FpsMeterOverlay.Instance.IsVisible;
                            if (!_lastFpsBtnActive.HasValue || _lastFpsBtnActive.Value != fpsActive)
                            {
                                _lastFpsBtnActive = fpsActive;
                                BtnToggleFpsOverlay.Content = fpsActive ? "FPS Overlay · On" : "FPS Overlay";
                            }
                        }

                        SyncActionButtonVisuals();

                        SetTextIfChanged(TxtDetectedCpu, telem.CpuName);
                        SetTextIfChanged(TxtDetectedGpu, telem.GpuName);
                        SetTextIfChanged(TxtGameModeState, telem.IsGameModeActive ? "Active" : "Standard");
                        SetTextIfChanged(TxtGameDvrState, telem.IsGameDvrDisabled ? "Disabled" : "Active");

                        if (telem.IsGameRunning)
                        {
                            bool isPreArmed = telem.ActiveGameName.IndexOf("(Pre-Armed)", StringComparison.OrdinalIgnoreCase) >= 0;
                            string cleanName = isPreArmed ? telem.ActiveGameName.Replace(" (Pre-Armed)", "") : telem.ActiveGameName;

                            SetTextIfChanged(DashHeroTitle, cleanName);
                            SetTextIfChanged(DashHeroDesc, isPreArmed
                                ? "Pre-armed · 0.500 ms timer & audio shield ready"
                                : "Active session · priority & pacing engaged");
                            SetTextIfChanged(StatusText, isPreArmed ? "Armed: " + cleanName : "Active: " + cleanName);

                            SolidColorBrush pillFg = isPreArmed ? FrozenTheme.BlueBrush : FrozenTheme.EmeraldBrush;
                            SolidColorBrush pillBg = isPreArmed ? FrozenTheme.BlueBgBrush : FrozenTheme.EmeraldBgBrush;
                            SolidColorBrush pillBorder = isPreArmed ? FrozenTheme.BlueBorderBrush : FrozenTheme.EmeraldBorderBrush;

                            if (TxtStatusBadge != null)
                            {
                                SetTextIfChanged(TxtStatusBadge, isPreArmed ? "Armed" : "Boosted");
                                if (!ReferenceEquals(TxtStatusBadge.Foreground, pillFg)) TxtStatusBadge.Foreground = pillFg;
                            }
                            SetBrushIfChanged(StatusBadgeBorder, pillBg, pillBorder);
                            if (StatusDot != null && !ReferenceEquals(StatusDot.Fill, pillFg)) StatusDot.Fill = pillFg;
                            SetTextIfChanged(TxtFooterStatus, string.Format("Active: {0} · {1:0.000} ms", cleanName, telem.CurrentTimerResolutionMs));
                        }
                        else
                        {
                            bool isManualBoost = _monitorService.IsManualBoostActive;

                            if (isCoolingNow)
                            {
                                if (TxtStatusBadge != null)
                                {
                                    SetTextIfChanged(TxtStatusBadge, "Cooling");
                                    if (!ReferenceEquals(TxtStatusBadge.Foreground, FrozenTheme.BlueBrush)) TxtStatusBadge.Foreground = FrozenTheme.BlueBrush;
                                }
                                SetTextIfChanged(StatusText, "Cooling (80% Cap)");
                                SetBrushIfChanged(StatusBadgeBorder, FrozenTheme.BlueBgBrush, FrozenTheme.BlueBorderBrush);
                                if (StatusDot != null && !ReferenceEquals(StatusDot.Fill, FrozenTheme.BlueBrush)) StatusDot.Fill = FrozenTheme.BlueBrush;
                            }
                            else if (isManualBoost)
                            {
                                if (TxtStatusBadge != null)
                                {
                                    SetTextIfChanged(TxtStatusBadge, "Boosted");
                                    if (!ReferenceEquals(TxtStatusBadge.Foreground, FrozenTheme.EmeraldBrush)) TxtStatusBadge.Foreground = FrozenTheme.EmeraldBrush;
                                }
                                SetTextIfChanged(StatusText, "Manual Boost Active");
                                SetBrushIfChanged(StatusBadgeBorder, FrozenTheme.EmeraldBgBrush, FrozenTheme.EmeraldBorderBrush);
                                if (StatusDot != null && !ReferenceEquals(StatusDot.Fill, FrozenTheme.EmeraldBrush)) StatusDot.Fill = FrozenTheme.EmeraldBrush;
                            }
                            else
                            {
                                SetTextIfChanged(DashHeroTitle, "Game Library");
                                SetTextIfChanged(DashHeroDesc, (_monitorService.Settings != null && _monitorService.Settings.AutoOptimizeOnGameLaunch)
                                    ? "Auto-boost active on game launch"
                                    : "Manual boost mode");
                                SetTextIfChanged(StatusText, "Monitoring");
                                if (TxtStatusBadge != null && TxtStatusBadge.Text != "Stock Defaults Restored")
                                {
                                    SetTextIfChanged(TxtStatusBadge, "Ready");
                                    if (!ReferenceEquals(TxtStatusBadge.Foreground, FrozenTheme.TextPrimary)) TxtStatusBadge.Foreground = FrozenTheme.TextPrimary;
                                }
                                SetBrushIfChanged(StatusBadgeBorder, FrozenTheme.StatusBadgeActiveBg, FrozenTheme.BorderSubtle);
                                if (StatusDot != null && !ReferenceEquals(StatusDot.Fill, FrozenTheme.StatusDotActive)) StatusDot.Fill = FrozenTheme.StatusDotActive;
                            }

                            SetTextIfChanged(TxtFooterStatus, string.Format("Zenith Ready · 0 games running · {0:0.000} ms", telem.CurrentTimerResolutionMs));
                        }
                    }
                    catch (Exception ex)
                    {
                        try
                        {
                            string errPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZenithOptimizer", "error.log");
                            File.AppendAllText(errPath, "[TelemetryUI] " + ex.ToString() + "\r\n");
                        }
                        catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                    }
                }));
            }
            catch (Exception ex)
            {
                try
                {
                    string errPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZenithOptimizer", "error.log");
                    File.AppendAllText(errPath, "[TelemetryInvoke] " + ex.ToString() + "\r\n");
                }
                catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
            }
        }

        private void OnGameStarted(GameProfile profile)
        {
            if (Dispatcher == null || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (UI.FpsMeterOverlay.Instance.IsVisible && !UI.FpsMeterOverlay.Instance.IsClickThrough)
                    UI.FpsMeterOverlay.Instance.Lock();
                Log(string.Format(">>> Game Detected: {0}. Engaged 0.500ms timer, audio shield, and priority.", profile.Name));
                PopulateGameProfiles();
            }));
        }

        private void OnGameExited(GameProfile profile)
        {
            if (Dispatcher == null || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                Log(string.Format("<<< Game Closed: {0}. Restored standard power plan and priorities.", profile.Name));
                PopulateGameProfiles();
            }));
        }

        private void OnLogMessage(string msg)
        {
            if (Dispatcher == null || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                Log(msg);
            }));
        }

        private void Log(string message)
        {
            try
            {
                if (Dispatcher == null || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (TxtEventLog == null) return;
                    string time = DateTime.Now.ToString("HH:mm:ss");
                    TxtEventLog.AppendText(string.Format("[{0}] {1}\r\n", time, message));

                    if (TxtEventLog.LineCount > MaxLogLines || TxtEventLog.Text.Length > 40000)
                    {
                        string text = TxtEventLog.Text;
                        string[] lines = text.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
                        if (lines.Length > TrimTargetLines)
                        {
                            int skip = lines.Length - TrimTargetLines;
                            TxtEventLog.Text = string.Join("\r\n", lines, skip, lines.Length - skip);
                        }
                    }

                    if (ViewLogs != null && ViewLogs.Visibility == Visibility.Visible)
                    {
                        TxtEventLog.ScrollToEnd();
                    }
                }));
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
        }

        private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (TxtEventLog == null || string.IsNullOrWhiteSpace(TxtEventLog.Text))
                {
                    ShowNotificationBanner("Activity log is empty", "info");
                    return;
                }
                Clipboard.SetText(TxtEventLog.Text);
                ShowNotificationBanner("Activity log copied to clipboard", "emerald");
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[MainWindow.Telemetry] Clipboard copy error: " + ex.Message);
                ShowNotificationBanner("Unable to copy log", "warning");
            }
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e)
        {
            if (TxtEventLog != null) TxtEventLog.Clear();
        }
    }
}
