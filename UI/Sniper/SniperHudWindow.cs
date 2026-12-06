using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ZenithOptimizer.Services;
using ZenithOptimizer.Services.Sniper;

namespace ZenithOptimizer.UI.Sniper
{
    public class SniperHudWindow
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
        private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010, SWP_SHOWWINDOW = 0x0040;

        private static readonly FontFamily MonoFont = new FontFamily("Consolas, Segoe UI");

        private Window _window;
        private Border _hudCard, _statusBadgeBorder, _colorSwatch, _btnPresetGreen, _btnPresetGold, _btnPresetCyan, _btnPresetPurple, _btnPresetOrange, _btnPresetCustom;
        private TextBlock _statusBadge, _colorText, _sensorPosText, _bidPosText, _bidModeBadge, _actionFlashText, _compactToggleBtn, _markersToggleBtn;
        private StackPanel _expandedBody;
        private DispatcherTimer _flashResetTimer;
        private SolidColorBrush _swatchBrush;
        private int _lastSwatchR = -1, _lastSwatchG = -1, _lastSwatchB = -1;
        private bool _isPickerActive = false;

        private Action _onToggleMarkersLock, _onToggleCompactMode, _onToggleMarkersVisibility, _onHide;

        public Window Window { get { return _window; } }

        public void Initialize(
            bool isCompactMode,
            bool isReticleLocked,
            bool areMarkersHidden,
            Action onToggleMarkersLock,
            Action onToggleCompactMode,
            Action onToggleMarkersVisibility,
            Action onHide)
        {
            _onToggleMarkersLock = onToggleMarkersLock;
            _onToggleCompactMode = onToggleCompactMode;
            _onToggleMarkersVisibility = onToggleMarkersVisibility;
            _onHide = onHide;

            _window = new Window
            {
                Title = "Zenith Sniper Gaming HUD",
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                Topmost = true,
                ShowActivated = false,
                ShowInTaskbar = false,
                SizeToContent = SizeToContent.Height,
                Width = isCompactMode ? 440 : 580,
                Left = Math.Max(20, (SystemParameters.PrimaryScreenWidth - (isCompactMode ? 440 : 580)) / 2),
                Top = 18
            };

            _window.Loaded += (s, e) =>
            {
                try
                {
                    var helper = new System.Windows.Interop.WindowInteropHelper(_window);
                    if (helper.Handle != IntPtr.Zero)
                    {
                        SetWindowDisplayAffinity(helper.Handle, WDA_EXCLUDEFROMCAPTURE);
                        int exStyle = GetWindowLong(helper.Handle, GWL_EXSTYLE);
                        SetWindowLong(helper.Handle, GWL_EXSTYLE, exStyle | WS_EX_NOACTIVATE);
                        SetWindowPos(helper.Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
                    }
                }
                catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
            };

            _hudCard = new Border
            {
                Background = SniperHudControls.BgBase,
                BorderBrush = SniperHudControls.Emerald,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = isCompactMode ? new Thickness(10, 5, 10, 5) : new Thickness(12, 8, 12, 8)
            };

            StackPanel rootPanel = new StackPanel { Orientation = Orientation.Vertical };

            Grid headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.MouseLeftButtonDown += (s, e) => { if (e.ChangedButton == MouseButton.Left) try { _window.DragMove(); } catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); } };

            StackPanel titlePanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.SizeAll };
            titlePanel.Children.Add(new TextBlock { Text = "ZENITH SNIPER", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = SniperHudControls.TextPrimary, VerticalAlignment = VerticalAlignment.Center });
            _swatchBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129));
            _colorSwatch = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(5), Background = _swatchBrush, BorderBrush = SniperHudControls.WhiteSoftBorder, BorderThickness = new Thickness(1), Margin = new Thickness(7, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            titlePanel.Children.Add(_colorSwatch);
            _colorText = new TextBlock { Text = "RGB(0,0,0)", FontSize = 8.5, FontFamily = MonoFont, Foreground = SniperHudControls.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
            titlePanel.Children.Add(_colorText);
            Grid.SetColumn(titlePanel, 0); headerGrid.Children.Add(titlePanel);

            _statusBadge = new TextBlock { Text = "ARMED · F7 / ESC", FontSize = 9.5, FontWeight = FontWeights.SemiBold, Foreground = SniperHudControls.Emerald, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _statusBadgeBorder = new Border { Background = SniperHudControls.EmeraldBg, BorderBrush = SniperHudControls.EmeraldBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(9, 3, 9, 3), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, ToolTip = "Click or press F7 / ESC to disarm", Child = _statusBadge };
            _statusBadgeBorder.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; var sn = RobloxBidSniperService.Instance; sn.IsArmed = !sn.IsArmed; };
            Grid.SetColumn(_statusBadgeBorder, 1); headerGrid.Children.Add(_statusBadgeBorder);

            StackPanel rightControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _actionFlashText = new TextBlock { Text = "", FontSize = 8.5, FontWeight = FontWeights.SemiBold, Foreground = SniperHudControls.Blue, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
            rightControls.Children.Add(_actionFlashText);

            rightControls.Children.Add(SniperHudControls.CreateActionPill("TEST", Color.FromRgb(59, 130, 246), "Dispatch single test snipe to verify input loop", () => { RobloxBidSniperService.Instance.TriggerTestClick(); FlashActionText("TEST FIRED", Color.FromRgb(59, 130, 246)); }));

            _compactToggleBtn = new TextBlock { Text = isCompactMode ? "▾" : "▴", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = SniperHudControls.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
            Border compactBorder = new Border { Background = SniperHudControls.BgCard, BorderBrush = SniperHudControls.BorderCard, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 1.5, 5, 1.5), Margin = new Thickness(2, 0, 4, 0), Cursor = Cursors.Hand, ToolTip = "Toggle compact micro-pill vs full control deck [Ctrl+F9]", Child = _compactToggleBtn };
            compactBorder.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; if (_onToggleCompactMode != null) _onToggleCompactMode(); };
            rightControls.Children.Add(compactBorder);

            TextBlock closeTxt = new TextBlock { Text = "✕", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = SniperHudControls.TextSecondary, VerticalAlignment = VerticalAlignment.Center };
            Border closeBorder = new Border { Background = SniperHudControls.BgCard, BorderBrush = SniperHudControls.BorderCard, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 1.5, 5, 1.5), Cursor = Cursors.Hand, ToolTip = "Close HUD [F9]", Child = closeTxt };
            closeBorder.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; if (_onHide != null) _onHide(); };
            rightControls.Children.Add(closeBorder);

            Grid.SetColumn(rightControls, 2); headerGrid.Children.Add(rightControls);
            rootPanel.Children.Add(headerGrid);

            _expandedBody = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(0, 7, 0, 0), Visibility = isCompactMode ? Visibility.Collapsed : Visibility.Visible };

            Grid setupGrid = new Grid();
            setupGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            setupGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border watchCard = new Border { Background = SniperHudControls.BgCard, BorderBrush = SniperHudControls.BorderCard, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 4, 0) };
            StackPanel watchPanel = new StackPanel { Orientation = Orientation.Vertical };
            watchPanel.Children.Add(new TextBlock { Text = "WATCH ZONE", FontSize = 8, FontWeight = FontWeights.SemiBold, Foreground = SniperHudControls.Blue });
            var curSniper = RobloxBidSniperService.Instance;
            _sensorPosText = new TextBlock { Text = string.Format("Spot: ({0}, {1})", curSniper.SensorPosition.X, curSniper.SensorPosition.Y), FontSize = 8.5, FontFamily = MonoFont, Foreground = SniperHudControls.TextPrimary, Margin = new Thickness(0, 1, 0, 4) };
            watchPanel.Children.Add(_sensorPosText);
            watchPanel.Children.Add(SniperHudControls.CreatePickerButton("Pick Spot", "F8", Color.FromRgb(59, 130, 246), "Click anywhere on screen to set optical sensor spot", () =>
            {
                SetPickerStatus("CLICK SENSOR SPOT...");
                SniperScreenPicker.PickCoordinate("SELECT OPTICAL SENSOR SPOT", (x, y) =>
                {
                    ClearPickerStatus();
                    RobloxBidSniperService.Instance.SetSensorPosition(x, y);
                    FlashActionText(string.Format("SPOT ({0}, {1})", x, y), Color.FromRgb(59, 130, 246));
                    ClickDispatchEngine.PlayBeep(1400, 80);
                }, () =>
                {
                    ClearPickerStatus();
                    FlashActionText("CANCELLED", Color.FromRgb(148, 163, 184));
                });
            }));
            watchCard.Child = watchPanel;
            Grid.SetColumn(watchCard, 0); setupGrid.Children.Add(watchCard);

            Border bidCard = new Border { Background = SniperHudControls.BgCard, BorderBrush = SniperHudControls.BorderCard, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(4, 0, 0, 0) };
            StackPanel bidPanel = new StackPanel { Orientation = Orientation.Vertical };
            StackPanel bidHeader = new StackPanel { Orientation = Orientation.Horizontal };
            bidHeader.Children.Add(new TextBlock { Text = "BID ACTION", FontSize = 8, FontWeight = FontWeights.SemiBold, Foreground = SniperHudControls.Emerald, VerticalAlignment = VerticalAlignment.Center });
            _bidModeBadge = new TextBlock { Text = curSniper.ClickTargetMode == "Hover" ? "HOVER" : "TARGET", FontSize = 7.5, FontWeight = FontWeights.SemiBold, Foreground = SniperHudControls.Amber, Margin = new Thickness(6, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = "Click to toggle Fixed Target vs Hover in-place" };
            _bidModeBadge.PreviewMouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true; var sn = RobloxBidSniperService.Instance;
                sn.ClickTargetMode = sn.ClickTargetMode == "Hover" ? "FixedTarget" : "Hover";
                _bidModeBadge.Text = sn.ClickTargetMode == "Hover" ? "HOVER" : "TARGET";
                FlashActionText(sn.ClickTargetMode == "Hover" ? "MODE: HOVER" : "MODE: TARGET", Color.FromRgb(16, 185, 129));
            };
            bidHeader.Children.Add(_bidModeBadge);
            bidPanel.Children.Add(bidHeader);
            _bidPosText = new TextBlock { Text = FormatBidTarget(curSniper), FontSize = 8.5, FontFamily = MonoFont, Foreground = SniperHudControls.TextPrimary, Margin = new Thickness(0, 1, 0, 4) };
            bidPanel.Children.Add(_bidPosText);
            bidPanel.Children.Add(SniperHudControls.CreatePickerButton("Pick Bid", "Ctrl+F8", Color.FromRgb(16, 185, 129), "Click the in-game BID button on screen to set target", () =>
            {
                SetPickerStatus("CLICK BID BUTTON...");
                SniperScreenPicker.PickCoordinate("SELECT BID BUTTON TARGET", (x, y) =>
                {
                    ClearPickerStatus();
                    RobloxBidSniperService.Instance.CalibrateTarget(x, y);
                    FlashActionText(string.Format("BID ({0}, {1})", x, y), Color.FromRgb(16, 185, 129));
                    ClickDispatchEngine.PlayBeep(1600, 90);
                }, () =>
                {
                    ClearPickerStatus();
                    FlashActionText("CANCELLED", Color.FromRgb(148, 163, 184));
                });
            }));
            bidCard.Child = bidPanel;
            Grid.SetColumn(bidCard, 1); setupGrid.Children.Add(bidCard);
            _expandedBody.Children.Add(setupGrid);

            StackPanel presetsRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 5) };
            presetsRow.Children.Add(new TextBlock { Text = "PRESET", FontSize = 8, FontWeight = FontWeights.SemiBold, Foreground = SniperHudControls.TextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            _btnPresetGreen = SniperHudControls.CreatePresetPill("Green", Color.FromRgb(16, 185, 129), () => { RobloxBidSniperService.Instance.SetColorPreset("Green"); UpdatePresetButtonsVisuals("Green"); });
            _btnPresetGold = SniperHudControls.CreatePresetPill("Gold", Color.FromRgb(245, 158, 11), () => { RobloxBidSniperService.Instance.SetColorPreset("Gold"); UpdatePresetButtonsVisuals("Gold"); });
            _btnPresetCyan = SniperHudControls.CreatePresetPill("Cyan", Color.FromRgb(59, 130, 246), () => { RobloxBidSniperService.Instance.SetColorPreset("Cyan"); UpdatePresetButtonsVisuals("Cyan"); });
            _btnPresetPurple = SniperHudControls.CreatePresetPill("Purple", Color.FromRgb(168, 85, 247), () => { RobloxBidSniperService.Instance.SetColorPreset("Purple"); UpdatePresetButtonsVisuals("Purple"); });
            _btnPresetOrange = SniperHudControls.CreatePresetPill("Orange", Color.FromRgb(249, 115, 22), () => { RobloxBidSniperService.Instance.SetColorPreset("Orange"); UpdatePresetButtonsVisuals("Orange"); });
            _btnPresetCustom = SniperHudControls.CreatePresetPill("Eyedropper", Color.FromRgb(226, 232, 240), () =>
            {
                SetPickerStatus("CLICK COLOR TO SAMPLE...");
                SniperScreenPicker.PickColor((r, g, b) =>
                {
                    ClearPickerStatus();
                    RobloxBidSniperService.Instance.CalibrateTargetColor(r, g, b, 45);
                    UpdatePresetButtonsVisuals("Custom");
                    FlashActionText(string.Format("RGB({0},{1},{2})", r, g, b), Color.FromRgb(245, 158, 11));
                    ClickDispatchEngine.PlayBeep(1800, 90);
                }, () =>
                {
                    ClearPickerStatus();
                    FlashActionText("CANCELLED", Color.FromRgb(148, 163, 184));
                });
            });
            presetsRow.Children.Add(_btnPresetGreen);
            presetsRow.Children.Add(_btnPresetGold);
            presetsRow.Children.Add(_btnPresetCyan);
            presetsRow.Children.Add(_btnPresetPurple);
            presetsRow.Children.Add(_btnPresetOrange);
            presetsRow.Children.Add(_btnPresetCustom);
            _expandedBody.Children.Add(presetsRow);

            StackPanel actionDeck = new StackPanel { Orientation = Orientation.Horizontal };
            actionDeck.Children.Add(SniperHudControls.CreateActionPill("TURBO 5x (V)", Color.FromRgb(245, 158, 11), "Execute 5 rapid bids in 250ms [V]", () => { RobloxBidSniperService.Instance.TurboBurstClick(5); FlashActionText("TURBO 5x", Color.FromRgb(245, 158, 11)); }));
            actionDeck.Children.Add(SniperHudControls.CreateActionPill("5s SNIPE", Color.FromRgb(245, 158, 11), "Arm countdown snipe for last 250ms of auction", () => { RobloxBidSniperService.Instance.TriggerAuctionTimerSnipe(5.0, 4); FlashActionText("5s ARMED", Color.FromRgb(245, 158, 11)); }));

            _markersToggleBtn = new TextBlock { Text = areMarkersHidden ? "Rings: Off" : "Rings: On", FontSize = 8.5, FontWeight = FontWeights.SemiBold, Foreground = areMarkersHidden ? SniperHudControls.TextSecondary : SniperHudControls.Emerald, VerticalAlignment = VerticalAlignment.Center };
            Border markersBorder = new Border { Background = SniperHudControls.BgCard, BorderBrush = SniperHudControls.BorderCard, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2.5, 6, 2.5), Margin = new Thickness(0, 0, 4, 0), Cursor = Cursors.Hand, ToolTip = "Toggle on-screen sensor/target rings [Ctrl+F6]", Child = _markersToggleBtn };
            markersBorder.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; if (_onToggleMarkersVisibility != null) _onToggleMarkersVisibility(); };
            actionDeck.Children.Add(markersBorder);

            _expandedBody.Children.Add(actionDeck);
            rootPanel.Children.Add(_expandedBody);

            _hudCard.Child = rootPanel;
            _window.Content = _hudCard;
            UpdatePresetButtonsVisuals(RobloxBidSniperService.Instance.ColorPreset);
        }

        private static string FormatBidTarget(RobloxBidSniperService sn)
        {
            if (sn.ClickTargetMode == "Hover") return "Target: Mouse Hover";
            return sn.CalibratedClickPosition.HasValue
                ? string.Format("Target: ({0}, {1})", sn.CalibratedClickPosition.Value.X, sn.CalibratedClickPosition.Value.Y)
                : "Target: Auto (+120px)";
        }

        public void ApplyCompactModeLayout(bool isCompact)
        {
            if (_window == null) return;
            if (_expandedBody != null) _expandedBody.Visibility = isCompact ? Visibility.Collapsed : Visibility.Visible;
            if (_compactToggleBtn != null) _compactToggleBtn.Text = isCompact ? "▾" : "▴";
            _hudCard.Padding = isCompact ? new Thickness(10, 5, 10, 5) : new Thickness(12, 8, 12, 8);
            _window.Width = isCompact ? 440 : 580;
        }

        public void UpdateLockVisuals(bool isLocked) { }

        public void UpdateMarkersVisuals(bool areHidden)
        {
            if (_markersToggleBtn != null)
            {
                _markersToggleBtn.Text = areHidden ? "Rings: Off" : "Rings: On";
                _markersToggleBtn.Foreground = areHidden ? SniperHudControls.TextSecondary : SniperHudControls.Emerald;
            }
        }

        public void UpdateTelemetry(int r, int g, int b, bool isMatch, string captureSource)
        {
            if (_swatchBrush != null && (r != _lastSwatchR || g != _lastSwatchG || b != _lastSwatchB))
            {
                _lastSwatchR = r; _lastSwatchG = g; _lastSwatchB = b;
                _swatchBrush.Color = Color.FromRgb((byte)r, (byte)g, (byte)b);
            }
            var sn = RobloxBidSniperService.Instance;
            if (_colorText != null)
            {
                _colorText.Text = isMatch ? string.Format("RGB({0},{1},{2}) · MATCH", r, g, b) : string.Format("RGB({0},{1},{2})", r, g, b);
                _colorText.Foreground = isMatch ? SniperHudControls.Emerald : SniperHudControls.TextSecondary;
            }
            if (_sensorPosText != null) _sensorPosText.Text = string.Format("Spot: ({0}, {1}) · {2}", sn.SensorPosition.X, sn.SensorPosition.Y, isMatch ? "MATCH" : (captureSource ?? "DC"));
            if (_bidPosText != null) _bidPosText.Text = FormatBidTarget(sn);
            if (!_isPickerActive && _statusBadge != null && _statusBadgeBorder != null)
            {
                _statusBadge.Text = sn.IsArmed ? (isMatch ? "MATCH · ESC TO STOP" : "ARMED · F7 / ESC") : "STANDBY · F7 TO ARM";
                _statusBadge.Foreground = sn.IsArmed ? SniperHudControls.Emerald : SniperHudControls.TextSecondary;
                _statusBadgeBorder.Background = sn.IsArmed ? SniperHudControls.EmeraldBg : SniperHudControls.BgCard;
                _statusBadgeBorder.BorderBrush = sn.IsArmed ? SniperHudControls.EmeraldBorder : SniperHudControls.BorderCard;
                _statusBadgeBorder.ToolTip = sn.IsArmed ? "Click or press F7 / ESC to disarm" : "Click or press F7 to arm auto-sniper";
                _hudCard.BorderBrush = sn.IsArmed ? SniperHudControls.Emerald : SniperHudControls.BorderStrong;
            }
        }

        private void SetPickerStatus(string prompt)
        {
            _isPickerActive = true;
            if (_statusBadge != null) { _statusBadge.Text = prompt; _statusBadge.Foreground = SniperHudControls.Amber; }
            if (_statusBadgeBorder != null) { _statusBadgeBorder.Background = SniperHudControls.AmberBg; _statusBadgeBorder.BorderBrush = SniperHudControls.Amber; }
        }

        public void ClearPickerStatus() { _isPickerActive = false; }

        public void FlashActionText(string text, Color color)
        {
            if (_actionFlashText == null) return;
            if (_flashResetTimer != null) { _flashResetTimer.Stop(); _flashResetTimer = null; }
            _actionFlashText.Text = text;
            _actionFlashText.Foreground = SniperHudControls.Freeze(color);
            _flashResetTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
            _flashResetTimer.Tick += (s, e) => { if (_actionFlashText != null) _actionFlashText.Text = ""; _flashResetTimer.Stop(); _flashResetTimer = null; };
            _flashResetTimer.Start();
        }

        private void UpdatePresetButtonsVisuals(string selectedPreset)
        {
            string p = (selectedPreset ?? "Green").ToLowerInvariant();
            SniperHudControls.SetPillActive(_btnPresetGreen, p == "green");
            SniperHudControls.SetPillActive(_btnPresetGold, p == "gold" || p == "yellow");
            SniperHudControls.SetPillActive(_btnPresetCyan, p == "cyan" || p == "blue");
            SniperHudControls.SetPillActive(_btnPresetPurple, p == "purple" || p == "violet");
            SniperHudControls.SetPillActive(_btnPresetOrange, p == "orange" || p == "red" || p == "frenzy");
            SniperHudControls.SetPillActive(_btnPresetCustom, p == "custom");
        }

        public void Show() { if (_window != null) _window.Show(); }
        public void Hide() { if (_window != null) _window.Hide(); }
        public void Close()
        {
            if (_flashResetTimer != null) { _flashResetTimer.Stop(); _flashResetTimer = null; }
            if (_window != null)
            {
                try { _window.Close(); } catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
                _window = null;
            }
        }
    }
}
