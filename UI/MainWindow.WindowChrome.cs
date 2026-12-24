using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private void BtnWinMinimize_Click(object sender, RoutedEventArgs e) { WindowState = WindowState.Minimized; }
        private void BtnWinMaximize_Click(object sender, RoutedEventArgs e) { ToggleMaximize(); }
        private void BtnWinClose_Click(object sender, RoutedEventArgs e) { Close(); }
        private void ToggleMaximize() { WindowState = (WindowState == WindowState.Maximized) ? WindowState.Normal : WindowState.Maximized; }
        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) { if (e.ClickCount == 2) ToggleMaximize(); }

        [DllImport("user32.dll", SetLastError = true)] private static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool ChangeWindowMessageFilter(uint message, uint dwFlag);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

        [StructLayout(LayoutKind.Sequential)] private struct MARGINS { public int cxLeftWidth, cxRightWidth, cyTopHeight, cyBottomHeight; }

        private const uint MSGFLT_ADD = 1, WM_SETICON = 0x0080;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20, DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2, SM_CXSMICON = 49, SM_CYSMICON = 50;
        private static readonly IntPtr ICON_SMALL = new IntPtr(0), ICON_BIG = new IntPtr(1);
        private static System.Drawing.Icon _persistentIconBig, _persistentIconSmall;

        private static System.Drawing.Icon LoadBestAppIcon(int width, int height)
        {
            try
            {
                foreach (string c in new[] { Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "app.ico"), Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"..\..\app.ico") })
                    if (File.Exists(c)) return new System.Drawing.Icon(c, width, height);
                try
                {
                    var sri = Application.GetResourceStream(new Uri("pack://application:,,,/ZenithOptimizer;component/app.ico", UriKind.Absolute))
                           ?? Application.GetResourceStream(new Uri("pack://application:,,,/app.ico", UriKind.RelativeOrAbsolute));
                    if (sri != null && sri.Stream != null)
                        using (var ms = new MemoryStream()) { sri.Stream.CopyTo(ms); ms.Position = 0; return new System.Drawing.Icon(ms, width, height); }
                }
                catch (Exception ex) { Debug.WriteLine("[Chrome] Pack icon: " + ex.Message); }
                using (var exeIcon = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location))
                    if (exeIcon != null) return new System.Drawing.Icon(exeIcon, width, height);
            }
            catch (Exception ex) { Debug.WriteLine("[Chrome] LoadBestAppIcon: " + ex.Message); }
            return null;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                int smW = Math.Max(16, GetSystemMetrics(SM_CXSMICON)), smH = Math.Max(16, GetSystemMetrics(SM_CYSMICON));
                _persistentIconBig = LoadBestAppIcon(64, 64) ?? LoadBestAppIcon(32, 32);
                _persistentIconSmall = LoadBestAppIcon(smW, smH) ?? LoadBestAppIcon(16, 16);
                if (_persistentIconBig != null) SendMessage(hwnd, WM_SETICON, ICON_BIG, _persistentIconBig.Handle);
                if (_persistentIconSmall != null) SendMessage(hwnd, WM_SETICON, ICON_SMALL, _persistentIconSmall.Handle);
                ApplyGlassmorphism(hwnd);
            }
            catch (Exception ex) { Debug.WriteLine("[Chrome] OnSourceInitialized: " + ex.Message); }
        }

        private void ApplyGlassmorphism(IntPtr hwnd)
        {
            try
            {
                var source = HwndSource.FromHwnd(hwnd);
                if (source != null)
                {
                    uint showMsg = App.RegisterWindowMessage(App.ShowWindowMessageName);
                    ChangeWindowMessageFilter(showMsg, MSGFLT_ADD);
                    source.AddHook((IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled) =>
                    {
                        if ((uint)m == showMsg) { Dispatcher.BeginInvoke((Action)RestoreFromTray); handled = true; }
                        return IntPtr.Zero;
                    });
                }
                var margins = new MARGINS { cyBottomHeight = 1 };
                DwmExtendFrameIntoClientArea(hwnd, ref margins);
                int corner = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));
                UpdateDwmDarkMode(hwnd, _isDarkMode);
            }
            catch (Exception ex) { Debug.WriteLine("[Chrome] Glassmorphism: " + ex.Message); }
        }

        public void UpdateDwmDarkMode(IntPtr hwnd, bool isDark)
        {
            try { if (hwnd != IntPtr.Zero) { int dm = isDark ? 1 : 0; DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dm, sizeof(int)); } }
            catch (Exception ex) { Debug.WriteLine("[Chrome] DarkMode: " + ex.Message); }
        }

        private System.Drawing.Icon GenerateTrayIcon()
        {
            try
            {
                int smW = Math.Max(16, GetSystemMetrics(SM_CXSMICON)), smH = Math.Max(16, GetSystemMetrics(SM_CYSMICON));
                var icon = LoadBestAppIcon(smW, smH) ?? LoadBestAppIcon(16, 16);
                if (icon != null) return icon;

                using (var bmp = new System.Drawing.Bitmap(32, 32))
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.Clear(System.Drawing.Color.Transparent);
                    using (var bg = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(14, 19, 31))) g.FillRectangle(bg, 1, 1, 30, 30);
                    using (var font = new System.Drawing.Font("Segoe UI", 15f, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel))
                    using (var fg = new System.Drawing.SolidBrush(System.Drawing.Color.White))
                        g.DrawString("Z", font, fg, new System.Drawing.RectangleF(0, 0, 32, 32), new System.Drawing.StringFormat { Alignment = System.Drawing.StringAlignment.Center, LineAlignment = System.Drawing.StringAlignment.Center });
                    IntPtr hIcon = bmp.GetHicon();
                    try { using (var tmp = System.Drawing.Icon.FromHandle(hIcon)) return (System.Drawing.Icon)tmp.Clone(); }
                    finally { DestroyIcon(hIcon); }
                }
            }
            catch (Exception ex) { Debug.WriteLine("[Chrome] TrayIcon: " + ex.Message); return System.Drawing.SystemIcons.Application; }
        }
    }
}
