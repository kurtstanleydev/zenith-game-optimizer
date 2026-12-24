using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace ZenithOptimizer.UI.Sniper
{
    public static class SniperHudControls
    {
        private const uint WDA_EXCLUDEFROMCAPTURE = 0x11, SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
        private const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_NOACTIVATE = 0x08000000;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
        [DllImport("user32.dll", SetLastError = true)] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", SetLastError = true)] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndAfter, int X, int Y, int cx, int cy, uint uFlags);

        internal static SolidColorBrush Freeze(Color c) { var b = new SolidColorBrush(c); if (b.CanFreeze) b.Freeze(); return b; }

        internal static readonly SolidColorBrush BgBase = Freeze(Color.FromArgb(245, 11, 14, 20));
        internal static readonly SolidColorBrush BgCard = Freeze(Color.FromArgb(220, 18, 23, 34));
        internal static readonly SolidColorBrush BgPill = Freeze(Color.FromArgb(200, 26, 34, 51));
        internal static readonly SolidColorBrush BgPillActive = Freeze(Color.FromArgb(235, 36, 48, 72));
        internal static readonly SolidColorBrush BorderCard = Freeze(Color.FromRgb(30, 37, 54));
        internal static readonly SolidColorBrush BorderStrong = Freeze(Color.FromRgb(45, 56, 79));
        internal static readonly SolidColorBrush TextPrimary = Freeze(Color.FromRgb(226, 232, 240));
        internal static readonly SolidColorBrush TextSecondary = Freeze(Color.FromRgb(148, 163, 184));
        internal static readonly SolidColorBrush TextMuted = Freeze(Color.FromRgb(100, 116, 139));
        internal static readonly SolidColorBrush Emerald = Freeze(Color.FromRgb(16, 185, 129));
        internal static readonly SolidColorBrush EmeraldBg = Freeze(Color.FromArgb(46, 16, 185, 129));
        internal static readonly SolidColorBrush EmeraldBorder = Freeze(Color.FromArgb(140, 16, 185, 129));
        internal static readonly SolidColorBrush Blue = Freeze(Color.FromRgb(59, 130, 246));
        internal static readonly SolidColorBrush Amber = Freeze(Color.FromRgb(245, 158, 11));
        internal static readonly SolidColorBrush AmberBg = Freeze(Color.FromArgb(52, 245, 158, 11));
        internal static readonly SolidColorBrush WhiteSoftBorder = Freeze(Color.FromArgb(80, 226, 232, 240));
        internal static readonly SolidColorBrush HitSurface = Freeze(Color.FromArgb(1, 0, 0, 0));

        internal static void ApplyOverlayStyle(Window win, bool clickThrough, bool topmostNoActivate = false)
        {
            if (win == null) return;
            try
            {
                IntPtr h = new WindowInteropHelper(win).Handle;
                if (h == IntPtr.Zero) return;
                SetWindowDisplayAffinity(h, WDA_EXCLUDEFROMCAPTURE);
                int ex = GetWindowLong(h, GWL_EXSTYLE);
                if (topmostNoActivate)
                {
                    SetWindowLong(h, GWL_EXSTYLE, ex | WS_EX_NOACTIVATE);
                    SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
                }
                else
                {
                    SetWindowLong(h, GWL_EXSTYLE, clickThrough ? (ex | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE) : (ex & ~WS_EX_TRANSPARENT & ~WS_EX_NOACTIVATE));
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        internal static void GetDpi(Visual v, out double sx, out double sy)
        {
            sx = sy = 1.0;
            var src = PresentationSource.FromVisual(v);
            if (src != null && src.CompositionTarget != null) { sx = src.CompositionTarget.TransformToDevice.M11; sy = src.CompositionTarget.TransformToDevice.M22; }
        }

        public static void SetPillActive(Border pill, bool isActive)
        {
            if (pill == null) return;
            pill.Background = isActive ? BgPillActive : BgCard;
            pill.BorderThickness = new Thickness(isActive ? 1.5 : 1);
        }

        public static Border CreatePresetPill(string label, Color color, Action onClick)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new Border { Width = 7, Height = 7, CornerRadius = new CornerRadius(3.5), Background = Freeze(color), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = label, FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = TextPrimary, VerticalAlignment = VerticalAlignment.Center });
            var b = new Border { Background = BgCard, BorderBrush = Freeze(Color.FromArgb(90, color.R, color.G, color.B)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2.5, 6, 2.5), Margin = new Thickness(0, 0, 5, 0), Cursor = Cursors.Hand, Child = sp };
            b.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; if (onClick != null) onClick(); };
            return b;
        }

        public static Border CreatePickerButton(string label, string keyHint, Color accent, string tooltip, Action onClick)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = label, FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = Freeze(accent), VerticalAlignment = VerticalAlignment.Center });
            if (!string.IsNullOrEmpty(keyHint))
                sp.Children.Add(new Border { Background = BgPill, CornerRadius = new CornerRadius(3), Padding = new Thickness(4, 0.5, 4, 0.5), Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = keyHint, FontSize = 8, FontWeight = FontWeights.SemiBold, Foreground = TextSecondary } });
            var b = new Border { Background = BgCard, BorderBrush = Freeze(Color.FromArgb(110, accent.R, accent.G, accent.B)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(7, 3, 7, 3), Margin = new Thickness(0, 0, 4, 0), Cursor = Cursors.Hand, ToolTip = tooltip, Child = sp };
            b.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; if (onClick != null) onClick(); };
            return b;
        }

        public static Border CreateActionPill(string text, Color color, string tooltip, Action onClick)
        {
            var b = new Border { Background = BgCard, BorderBrush = Freeze(Color.FromArgb(100, color.R, color.G, color.B)), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2.5, 6, 2.5), Margin = new Thickness(0, 0, 4, 0), Cursor = Cursors.Hand, ToolTip = tooltip, Child = new TextBlock { Text = text, FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = Freeze(color), VerticalAlignment = VerticalAlignment.Center } };
            b.PreviewMouseLeftButtonDown += (s, e) => { e.Handled = true; if (onClick != null) onClick(); };
            return b;
        }
    }
}
