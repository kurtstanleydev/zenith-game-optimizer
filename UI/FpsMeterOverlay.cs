using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using ZenithOptimizer.Models;
using ZenithOptimizer.Services;

namespace ZenithOptimizer.UI
{
    public class FpsMeterOverlay : IDisposable
    {
        private const int HOTKEY_ID_TOGGLE = 0xF010, HOTKEY_ID_LOCK = 0xF011, WM_HOTKEY = 0x0312, GWL_EXSTYLE = -20;
        private const uint MOD_NONE = 0x0000, MOD_CONTROL = 0x0002, MOD_NOREPEAT = 0x4000, VK_F10 = 0x79, WDA_EXCLUDEFROMCAPTURE = 0x11;
        private const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000;
        private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
        [DllImport("user32.dll", SetLastError = true)] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", SetLastError = true)] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private static FpsMeterOverlay _instance;
        private static readonly object _syncRoot = new object();
        public static FpsMeterOverlay Instance { get { if (_instance == null) lock (_syncRoot) { if (_instance == null) _instance = new FpsMeterOverlay(); } return _instance; } }

        private static SolidColorBrush B(byte r, byte g, byte b, byte a = 255) { var br = new SolidColorBrush(Color.FromArgb(a, r, g, b)); if (br.CanFreeze) br.Freeze(); return br; }
        private static readonly SolidColorBrush BrushEmerald = B(16, 185, 129), BrushAmber = B(245, 158, 11), BrushCrimson = B(239, 68, 68);
        private static readonly SolidColorBrush BrushObsidianBg = B(11, 14, 20, 242), BrushObsidianBorder = B(30, 37, 54), BrushObsidianBorderHover = B(45, 56, 79);
        private static readonly SolidColorBrush BrushTextPrimary = B(226, 232, 240), BrushTextSecondary = B(148, 163, 184), BrushTextMuted = B(100, 116, 139);

        private Window _overlayWindow;
        private Border _cardBorder;
        private Ellipse _statusDot;
        private TextBlock _fpsText, _frameTimeText, _lowText;
        private HwndSource _hwndSource;
        private volatile bool _isClickThrough, _isVisible;
        private bool _isHookRegistered, _isDragging;
        private DateTime _lastToggleTime = DateTime.MinValue, _lastLockToggleTime = DateTime.MinValue;
        private readonly object _toggleLock = new object();
        private double _lastDispFps = -1, _lastDispFt = -1, _lastDispLow = -1;
        private int _lastColorTier = -1, _lastSavedX = int.MinValue, _lastSavedY = int.MinValue;

        public bool IsVisible { get { return _isVisible; } }
        public bool IsClickThrough { get { return _isClickThrough; } }
        public bool IsLocked { get { return _isClickThrough; } }
        public Window OverlayWindow { get { return _overlayWindow; } }
        public int X { get { return _overlayWindow != null ? (int)Math.Round(_overlayWindow.Left) : -1; } }
        public int Y { get { return _overlayWindow != null ? (int)Math.Round(_overlayWindow.Top) : -1; } }
        public event Action<bool> OnLockStateChanged;

        public void Initialize()
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.Invoke((Action)(() =>
            {
                if (_overlayWindow != null) return;
                CreateWindow();
                try { new WindowInteropHelper(_overlayWindow).EnsureHandle(); RegisterHotkeys(); }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
                FpsMeterService.Instance.OnFpsUpdated += OnFpsUpdated;
            }));
        }

        private void CreateWindow()
        {
            var settings = OptimizationSettings.Load();
            double vL = SystemParameters.VirtualScreenLeft, vT = SystemParameters.VirtualScreenTop, vW = SystemParameters.VirtualScreenWidth, vH = SystemParameters.VirtualScreenHeight;
            double left = Math.Max(20, SystemParameters.PrimaryScreenWidth - 225), top = 16;
            if (settings != null && settings.FpsMeterX != -1 && settings.FpsMeterY != -1 &&
                settings.FpsMeterX >= vL && settings.FpsMeterX < (vL + vW - 50) && settings.FpsMeterY >= vT && settings.FpsMeterY < (vT + vH - 30))
            { left = settings.FpsMeterX; top = settings.FpsMeterY; }

            _overlayWindow = new Window
            {
                Title = "Zenith FPS Meter Overlay", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                Topmost = true, ShowActivated = false, ShowInTaskbar = false, SizeToContent = SizeToContent.WidthAndHeight,
                MinWidth = 175, MinHeight = 28, Left = left, Top = top
            };
            _overlayWindow.SourceInitialized += (s, e) => { ApplyWindowStyles(); RegisterHotkeys(); };
            _overlayWindow.Loaded += (s, e) => ApplyWindowStyles();
            _overlayWindow.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ChangedButton != MouseButton.Left || _isClickThrough) return;
                _isDragging = true;
                try { _overlayWindow.DragMove(); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                finally { _isDragging = false; SavePosition(); }
            };
            _overlayWindow.MouseRightButtonDown += (s, e) => { e.Handled = true; ToggleLock(); };
            _overlayWindow.LocationChanged += (s, e) => { if (!_isClickThrough && !_isDragging && _overlayWindow != null) SavePosition(); };

            var monoFont = new FontFamily("Consolas, Segoe UI");
            _statusDot = new Ellipse { Width = 6, Height = 6, Fill = BrushEmerald, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _fpsText = new TextBlock { Text = "60 FPS", FontSize = 11, FontWeight = FontWeights.SemiBold, FontFamily = monoFont, Foreground = BrushTextPrimary, VerticalAlignment = VerticalAlignment.Center };
            _frameTimeText = new TextBlock { Text = "16.6ms", FontSize = 10, FontFamily = monoFont, Foreground = BrushTextSecondary, VerticalAlignment = VerticalAlignment.Center };
            _lowText = new TextBlock { Text = "1% 58", FontSize = 9.5, FontFamily = monoFont, Foreground = BrushTextMuted, VerticalAlignment = VerticalAlignment.Center };

            var panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            panel.Children.Add(_statusDot);
            panel.Children.Add(_fpsText);
            panel.Children.Add(new TextBlock { Text = " · ", FontSize = 10, Foreground = BrushTextMuted, VerticalAlignment = VerticalAlignment.Center });
            panel.Children.Add(_frameTimeText);
            panel.Children.Add(new TextBlock { Text = " · ", FontSize = 10, Foreground = BrushTextMuted, VerticalAlignment = VerticalAlignment.Center });
            panel.Children.Add(_lowText);

            _cardBorder = new Border
            {
                Background = BrushObsidianBg, BorderBrush = BrushObsidianBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 4, 9, 4), Cursor = _isClickThrough ? Cursors.Arrow : Cursors.SizeAll,
                ToolTip = "Zenith FPS Meter · Drag to position · Right-click for click-through", Child = panel
            };
            _cardBorder.MouseEnter += (s, e) => { if (!_isClickThrough) _cardBorder.BorderBrush = BrushObsidianBorderHover; };
            _cardBorder.MouseLeave += (s, e) => _cardBorder.BorderBrush = BrushObsidianBorder;
            _overlayWindow.Content = _cardBorder;
        }

        private void ApplyWindowStyles()
        {
            if (_overlayWindow == null) return;
            try
            {
                IntPtr hWnd = new WindowInteropHelper(_overlayWindow).Handle;
                if (hWnd == IntPtr.Zero) return;
                SetWindowDisplayAffinity(hWnd, WDA_EXCLUDEFROMCAPTURE);
                int ex = GetWindowLong(hWnd, GWL_EXSTYLE) | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED;
                ex = _isClickThrough ? (ex | WS_EX_TRANSPARENT) : (ex & ~WS_EX_TRANSPARENT);
                SetWindowLong(hWnd, GWL_EXSTYLE, ex);
                SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private void RegisterHotkeys()
        {
            if (_overlayWindow == null || _isHookRegistered) return;
            try
            {
                IntPtr hWnd = new WindowInteropHelper(_overlayWindow).Handle;
                if (hWnd == IntPtr.Zero) return;
                _hwndSource = HwndSource.FromHwnd(hWnd);
                if (_hwndSource != null) { _hwndSource.AddHook(HwndMessageHook); _isHookRegistered = true; }
                RegisterHotKey(hWnd, HOTKEY_ID_TOGGLE, MOD_NONE | MOD_NOREPEAT, VK_F10);
                RegisterHotKey(hWnd, HOTKEY_ID_LOCK, MOD_CONTROL | MOD_NOREPEAT, VK_F10);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private void UnregisterHotkeys()
        {
            if (_overlayWindow == null) return;
            try
            {
                IntPtr hWnd = new WindowInteropHelper(_overlayWindow).Handle;
                if (hWnd != IntPtr.Zero) { UnregisterHotKey(hWnd, HOTKEY_ID_TOGGLE); UnregisterHotKey(hWnd, HOTKEY_ID_LOCK); }
                if (_hwndSource != null && _isHookRegistered) { _hwndSource.RemoveHook(HwndMessageHook); _isHookRegistered = false; }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private IntPtr HwndMessageHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HOTKEY_ID_LOCK) { ToggleLock(); handled = true; }
                else if (id == HOTKEY_ID_TOGGLE) { Toggle(); handled = true; }
            }
            return IntPtr.Zero;
        }

        public void SetClickThrough(bool clickThrough)
        {
            _isClickThrough = clickThrough;
            if (Application.Current == null || _overlayWindow == null) return;
            Application.Current.Dispatcher.Invoke((Action)(() =>
            {
                ApplyWindowStyles();
                if (_cardBorder != null)
                {
                    _cardBorder.Cursor = _isClickThrough ? Cursors.Arrow : Cursors.SizeAll;
                    _cardBorder.BorderBrush = BrushObsidianBorder; _cardBorder.Background = BrushObsidianBg;
                    _cardBorder.ToolTip = _isClickThrough ? "Zenith FPS Meter · [Ctrl+F10] to unlock drag" : "Zenith FPS Meter · Drag to position · Right-click for click-through";
                }
                try { if (OnLockStateChanged != null) OnLockStateChanged(!_isClickThrough); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
            }));
        }

        public void ToggleLock()
        {
            lock (_toggleLock) { if ((DateTime.UtcNow - _lastLockToggleTime).TotalMilliseconds < 250) return; _lastLockToggleTime = DateTime.UtcNow; }
            SetClickThrough(!_isClickThrough);
        }

        public void Lock() { SetClickThrough(true); }
        public void Unlock() { SetClickThrough(false); }

        public void SetPosition(int x, int y)
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.Invoke((Action)(() => { if (_overlayWindow == null) Initialize(); if (_overlayWindow != null) { _overlayWindow.Left = x; _overlayWindow.Top = y; SavePosition(); } }));
        }

        public void SavePosition()
        {
            if (_overlayWindow == null || double.IsNaN(_overlayWindow.Left) || double.IsNaN(_overlayWindow.Top)) return;
            try
            {
                double vL = SystemParameters.VirtualScreenLeft, vT = SystemParameters.VirtualScreenTop, vW = SystemParameters.VirtualScreenWidth, vH = SystemParameters.VirtualScreenHeight;
                double w = _overlayWindow.ActualWidth > 0 ? _overlayWindow.ActualWidth : 185, h = _overlayWindow.ActualHeight > 0 ? _overlayWindow.ActualHeight : 30;
                double cx = Math.Max(vL, Math.Min(_overlayWindow.Left, vL + vW - w)), cy = Math.Max(vT, Math.Min(_overlayWindow.Top, vT + vH - h));
                if (Math.Abs(_overlayWindow.Left - cx) > 1.0) _overlayWindow.Left = cx;
                if (Math.Abs(_overlayWindow.Top - cy) > 1.0) _overlayWindow.Top = cy;
                int x = (int)Math.Round(cx), y = (int)Math.Round(cy);
                if (x == _lastSavedX && y == _lastSavedY) return;
                _lastSavedX = x; _lastSavedY = y;
                var s = OptimizationSettings.Load(); if (s != null) { s.FpsMeterX = x; s.FpsMeterY = y; s.Save(); }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        public void Show()
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.Invoke((Action)(() =>
            {
                Initialize();
                if (_overlayWindow == null) return;
                _overlayWindow.Show(); _isVisible = true; ApplyWindowStyles();
                FpsMeterService.Instance.Resume(); FpsMeterService.Instance.Start();
                PersistEnabledAsync(true);
            }));
        }

        public void Hide()
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.Invoke((Action)(() =>
            {
                if (_overlayWindow == null) return;
                _overlayWindow.Hide(); _isVisible = false;
                FpsMeterService.Instance.Pause(); FpsMeterService.Instance.Stop();
                PersistEnabledAsync(false);
            }));
        }

        private static void PersistEnabledAsync(bool enabled)
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                try { var s = OptimizationSettings.Load(); if (s != null && s.IsFpsMeterEnabled != enabled) { s.IsFpsMeterEnabled = enabled; s.Save(); } }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
            });
        }

        public void Toggle()
        {
            lock (_toggleLock) { if ((DateTime.UtcNow - _lastToggleTime).TotalMilliseconds < 250) return; _lastToggleTime = DateTime.UtcNow; }
            if (_isVisible) Hide(); else Show();
        }

        private void OnFpsUpdated(double fps, double ft, double low)
        {
            if (!_isVisible || _overlayWindow == null || Application.Current == null) return;
            var disp = Application.Current.Dispatcher;
            if (disp.CheckAccess()) ApplyMetrics(fps, ft, low); else disp.BeginInvoke((Action)(() => ApplyMetrics(fps, ft, low)));
        }

        private void ApplyMetrics(double fps, double ft, double low)
        {
            if (_fpsText != null && fps != _lastDispFps) { _lastDispFps = fps; _fpsText.Text = string.Format("{0:0} FPS", fps); }
            if (_frameTimeText != null && ft != _lastDispFt) { _lastDispFt = ft; _frameTimeText.Text = string.Format("{0:0.0}ms", ft); }
            if (_lowText != null && low != _lastDispLow) { _lastDispLow = low; _lowText.Text = string.Format("1% {0:0}", low); }
            if (_statusDot != null)
            {
                int tier = fps >= 60.0 ? 2 : (fps >= 30.0 ? 1 : 0);
                if (tier != _lastColorTier) { _lastColorTier = tier; _statusDot.Fill = tier == 2 ? BrushEmerald : (tier == 1 ? BrushAmber : BrushCrimson); }
            }
        }

        public void Dispose() { UnregisterHotkeys(); FpsMeterService.Instance.OnFpsUpdated -= OnFpsUpdated; Hide(); }
    }
}
