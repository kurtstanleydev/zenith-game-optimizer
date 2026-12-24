using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZenithOptimizer.Models;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private System.Windows.Threading.DispatcherTimer _toastTimer;
        private readonly Dictionary<Color, SolidColorBrush[]> _pulseBrushCache = new Dictionary<Color, SolidColorBrush[]>();
        private string _lastTrayText;
        private int _lastTimerMicros = -1, _lastCpuTenths = -1, _lastCoresCount = -1, _lastRamPctInt = -1, _lastRamUsedTenths = -1, _lastRamTotalTenths = -1;
        private double _lastRamBarVal = -1.0;
        private bool? _lastFpsBtnActive;
        private const int MaxLogLines = 500, TrimTargetLines = 400;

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
                    ToastDot.Fill = (type == "boost" || type == "emerald" || type == "success") ? FrozenTheme.EmeraldBrush
                        : (type == "cooling" || type == "cyan" || type == "blue") ? FrozenTheme.BlueBrush
                        : (type == "warning" || type == "amber") ? FrozenTheme.AmberBrush
                        : (type == "danger" || type == "error") ? FrozenTheme.CrimsonBrush
                        : FrozenTheme.StatusDotActive;
                }

                ToastNotification.Visibility = Visibility.Visible;
                ToastNotification.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(160))) { EasingFunction = SharedEaseOut });
                var tt = ToastNotification.RenderTransform as TranslateTransform;
                if (tt != null) tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10.0, 0.0, new Duration(TimeSpan.FromMilliseconds(160))) { EasingFunction = SharedEaseOut });

                if (_toastTimer == null)
                {
                    _toastTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3.0) };
                    _toastTimer.Tick += (s, e) =>
                    {
                        var fade = new DoubleAnimation(ToastNotification.Opacity, 0.0, new Duration(TimeSpan.FromMilliseconds(140))) { EasingFunction = SharedEaseIn };
                        fade.Completed += (cs, ce) => ToastNotification.Visibility = Visibility.Collapsed;
                        ToastNotification.BeginAnimation(UIElement.OpacityProperty, fade);
                        _toastTimer.Stop();
                    };
                }
                else _toastTimer.Stop();
                _toastTimer.Start();
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private static void SetTextIfChanged(TextBlock tb, string val)
        {
            if (tb != null && !string.Equals(tb.Text, val, StringComparison.Ordinal)) tb.Text = val;
        }

        private static void SetBrushIfChanged(Border border, Brush bg, Brush borderBrush)
        {
            if (border == null) return;
            if (!ReferenceEquals(border.Background, bg)) border.Background = bg;
            if (!ReferenceEquals(border.BorderBrush, borderBrush)) border.BorderBrush = borderBrush;
        }

        private void ApplyStatusPill(string badgeText, Brush fg, Brush bg, Brush borderBrush, Brush dotFill)
        {
            if (TxtStatusBadge != null) { SetTextIfChanged(TxtStatusBadge, badgeText); if (!ReferenceEquals(TxtStatusBadge.Foreground, fg)) TxtStatusBadge.Foreground = fg; }
            SetBrushIfChanged(StatusBadgeBorder, bg, borderBrush);
            if (StatusDot != null && !ReferenceEquals(StatusDot.Fill, dotFill)) StatusDot.Fill = dotFill;
        }

        public void UpdateEnginePulseBadge(string statusText, Color dotColor)
        {
            try
            {
                SolidColorBrush[] trio;
                if (!_pulseBrushCache.TryGetValue(dotColor, out trio))
                {
                    trio = new[]
                    {
                        FrozenTheme.Freeze(new SolidColorBrush(dotColor)),
                        FrozenTheme.Freeze(new SolidColorBrush(Color.FromArgb(26, dotColor.R, dotColor.G, dotColor.B))),
                        FrozenTheme.Freeze(new SolidColorBrush(Color.FromArgb(90, dotColor.R, dotColor.G, dotColor.B)))
                    };
                    _pulseBrushCache[dotColor] = trio;
                }
                ApplyStatusPill(statusText, trio[0], trio[1], trio[2], trio[0]);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private static string FormatTrayText(string raw) { return string.IsNullOrEmpty(raw) ? "Zenith Game Optimizer" : (raw.Length <= 63 ? raw : raw.Substring(0, 60) + "..."); }

        private static void AppendTelemetryError(string tag, Exception ex)
        {
            try { File.AppendAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"ZenithOptimizer\error.log"), tag + " " + ex + "\r\n"); }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
        }

        private void OnTelemetryUpdated(SystemTelemetry telem)
        {
            try
            {
                if (Dispatcher == null || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    try
                    {
                        if (_notifyIcon != null)
                        {
                            try
                            {
                                string trayText = FormatTrayText(telem.IsGameRunning ? ("Zenith: " + telem.ActiveGameName) : "Zenith Game Optimizer");
                                if (!string.Equals(_lastTrayText, trayText, StringComparison.Ordinal)) { _lastTrayText = trayText; _notifyIcon.Text = trayText; }
                            }
                            catch (Exception ex) { Debug.WriteLine(ex.Message); }
                        }

                        if (this.Visibility != Visibility.Visible || this.WindowState == WindowState.Minimized) return;

                        int timerMicros = (int)Math.Round(telem.CurrentTimerResolutionMs * 1000.0);
                        if (timerMicros != _lastTimerMicros) { _lastTimerMicros = timerMicros; SetTextIfChanged(TxtTimerRes, string.Format("{0:0.000} ms", telem.CurrentTimerResolutionMs)); }

                        int cpuTenths = (int)Math.Round(telem.CpuUsagePercent * 10.0);
                        if (cpuTenths != _lastCpuTenths) { _lastCpuTenths = cpuTenths; SetTextIfChanged(TxtCpuLoad, string.Format("{0:0.0} %", telem.CpuUsagePercent)); }

                        if (telem.PhysicalCoreCount != _lastCoresCount) { _lastCoresCount = telem.PhysicalCoreCount; SetTextIfChanged(TxtCpuCores, string.Format("{0} Cores", telem.PhysicalCoreCount)); }

                        int ramPctInt = (int)Math.Round(telem.RamUsagePercent);
                        if (ramPctInt != _lastRamPctInt) { _lastRamPctInt = ramPctInt; SetTextIfChanged(TxtRamLoad, string.Format("{0:0} %", telem.RamUsagePercent)); }

                        int ramUsed = (int)Math.Round(telem.UsedRamGb * 10.0), ramTot = (int)Math.Round(telem.TotalRamGb * 10.0);
                        if (ramUsed != _lastRamUsedTenths || ramTot != _lastRamTotalTenths) { _lastRamUsedTenths = ramUsed; _lastRamTotalTenths = ramTot; SetTextIfChanged(TxtRamDetails, string.Format("{0:0.0} / {1:0.0} GB Used", telem.UsedRamGb, telem.TotalRamGb)); }

                        if (RamUsageBar != null)
                        {
                            double clamped = Math.Max(0, Math.Min(100, telem.RamUsagePercent));
                            if (Math.Abs(clamped - _lastRamBarVal) >= 0.5) { _lastRamBarVal = clamped; RamUsageBar.Value = clamped; }
                        }

                        SetTextIfChanged(TxtPowerPlan, telem.ActivePowerPlanName);
                        bool isCooling = _monitorService.PowerService.IsInstantCooldownActive();
                        SetTextIfChanged(TxtThermalState, isCooling ? "Cooldown (80%)" : (_monitorService.PowerService.IsLaptopThermalGuardActive() ? "Thermal Guard (99%)" : "Standard"));

                        if (BtnToggleFpsOverlay != null)
                        {
                            bool fpsOn = UI.FpsMeterOverlay.Instance.IsVisible;
                            if (!_lastFpsBtnActive.HasValue || _lastFpsBtnActive.Value != fpsOn) { _lastFpsBtnActive = fpsOn; BtnToggleFpsOverlay.Content = fpsOn ? "FPS Overlay · On" : "FPS Overlay"; }
                        }

                        SyncActionButtonVisuals();
                        SetTextIfChanged(TxtDetectedCpu, telem.CpuName);
                        SetTextIfChanged(TxtDetectedGpu, telem.GpuName);
                        SetTextIfChanged(TxtGameModeState, telem.IsGameModeActive ? "Active" : "Standard");
                        SetTextIfChanged(TxtGameDvrState, telem.IsGameDvrDisabled ? "Disabled" : "Active");

                        if (telem.IsGameRunning)
                        {
                            bool preArmed = telem.ActiveGameName.IndexOf("(Pre-Armed)", StringComparison.OrdinalIgnoreCase) >= 0;
                            string cleanName = preArmed ? telem.ActiveGameName.Replace(" (Pre-Armed)", "") : telem.ActiveGameName;
                            SetTextIfChanged(DashHeroTitle, cleanName);
                            SetTextIfChanged(DashHeroDesc, preArmed ? "Pre-armed · 0.500 ms timer & audio shield ready" : "Active session · priority & pacing engaged");
                            SetTextIfChanged(StatusText, (preArmed ? "Armed: " : "Active: ") + cleanName);
                            ApplyStatusPill(preArmed ? "Armed" : "Boosted",
                                preArmed ? FrozenTheme.BlueBrush : FrozenTheme.EmeraldBrush,
                                preArmed ? FrozenTheme.BlueBgBrush : FrozenTheme.EmeraldBgBrush,
                                preArmed ? FrozenTheme.BlueBorderBrush : FrozenTheme.EmeraldBorderBrush,
                                preArmed ? FrozenTheme.BlueBrush : FrozenTheme.EmeraldBrush);
                            SetTextIfChanged(TxtFooterStatus, string.Format("Active: {0} · {1:0.000} ms", cleanName, telem.CurrentTimerResolutionMs));
                        }
                        else
                        {
                            if (isCooling)
                            {
                                SetTextIfChanged(StatusText, "Cooling (80% Cap)");
                                ApplyStatusPill("Cooling", FrozenTheme.BlueBrush, FrozenTheme.BlueBgBrush, FrozenTheme.BlueBorderBrush, FrozenTheme.BlueBrush);
                            }
                            else if (_monitorService.IsManualBoostActive)
                            {
                                SetTextIfChanged(StatusText, "Manual Boost Active");
                                ApplyStatusPill("Boosted", FrozenTheme.EmeraldBrush, FrozenTheme.EmeraldBgBrush, FrozenTheme.EmeraldBorderBrush, FrozenTheme.EmeraldBrush);
                            }
                            else
                            {
                                SetTextIfChanged(DashHeroTitle, "Game Library");
                                SetTextIfChanged(DashHeroDesc, (_monitorService.Settings != null && _monitorService.Settings.AutoOptimizeOnGameLaunch) ? "Auto-boost active on game launch" : "Manual boost mode");
                                SetTextIfChanged(StatusText, "Monitoring");
                                if (TxtStatusBadge != null && TxtStatusBadge.Text != "Stock Defaults Restored")
                                    ApplyStatusPill("Ready", FrozenTheme.TextPrimary, FrozenTheme.StatusBadgeActiveBg, FrozenTheme.BorderSubtle, FrozenTheme.StatusDotActive);
                            }
                            SetTextIfChanged(TxtFooterStatus, string.Format("Zenith Ready · 0 games running · {0:0.000} ms", telem.CurrentTimerResolutionMs));
                        }
                    }
                    catch (Exception ex) { AppendTelemetryError("[TelemetryUI]", ex); }
                }));
            }
            catch (Exception ex) { AppendTelemetryError("[TelemetryInvoke]", ex); }
        }

        private void OnGameStarted(GameProfile profile)
        {
            if (Dispatcher == null || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                if (UI.FpsMeterOverlay.Instance.IsVisible && !UI.FpsMeterOverlay.Instance.IsClickThrough) UI.FpsMeterOverlay.Instance.Lock();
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

        private void OnLogMessage(string msg) { Log(msg); }

        private void Log(string message)
        {
            try
            {
                if (Dispatcher == null || Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (TxtEventLog == null) return;
                    TxtEventLog.AppendText(string.Format("[{0:HH:mm:ss}] {1}\r\n", DateTime.Now, message));
                    if (TxtEventLog.LineCount > MaxLogLines || TxtEventLog.Text.Length > 40000)
                    {
                        string[] lines = TxtEventLog.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                        if (lines.Length > TrimTargetLines)
                            TxtEventLog.Text = string.Join("\r\n", lines, lines.Length - TrimTargetLines, TrimTargetLines);
                    }
                    if (ViewLogs != null && ViewLogs.Visibility == Visibility.Visible) TxtEventLog.ScrollToEnd();
                }));
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private void BtnCopyLog_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (TxtEventLog == null || string.IsNullOrWhiteSpace(TxtEventLog.Text)) { ShowNotificationBanner("Activity log is empty", "info"); return; }
                Clipboard.SetText(TxtEventLog.Text);
                ShowNotificationBanner("Activity log copied to clipboard", "emerald");
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); ShowNotificationBanner("Unable to copy log", "warning"); }
        }

        private void BtnClearLog_Click(object sender, RoutedEventArgs e) { if (TxtEventLog != null) TxtEventLog.Clear(); }
    }
}
