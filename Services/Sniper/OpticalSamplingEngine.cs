using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ZenithOptimizer.Services.Sniper
{
    public static class OpticalSamplingEngine
    {
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr hdc, int nXPos, int nYPos);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
        [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteObject(IntPtr hObject);
        [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool BitBlt(IntPtr hdc, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)] private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);
        [DllImport("kernel32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr hObject);

        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000, PW_RENDERFULLCONTENT = 0x2, SRCCOPY = 0x00CC0020;
        private static IntPtr _cachedRobloxHwnd = IntPtr.Zero;
        private static int _lastEnumTick;
        private static bool _hasEnumCache;

        public static IntPtr FindRobloxClientHwnd()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg != IntPtr.Zero && IsRobloxClientWindow(fg)) { _cachedRobloxHwnd = fg; _lastEnumTick = Environment.TickCount; _hasEnumCache = true; return fg; }
            IntPtr found = FindWindow("WINDOWSCLIENT", null);
            if (found != IntPtr.Zero && IsRobloxClientWindow(found)) { _cachedRobloxHwnd = found; _lastEnumTick = Environment.TickCount; _hasEnumCache = true; return found; }
            if (_hasEnumCache && unchecked((uint)(Environment.TickCount - _lastEnumTick)) < 500u)
            {
                if (_cachedRobloxHwnd == IntPtr.Zero) return IntPtr.Zero;
                if (IsWindowVisible(_cachedRobloxHwnd) && !IsIconic(_cachedRobloxHwnd)) return _cachedRobloxHwnd;
            }

            IntPtr best = IntPtr.Zero; long bestArea = 0;
            try
            {
                EnumWindows((h, lp) =>
                {
                    RECT rc;
                    if (IsRobloxClientWindow(h) && GetClientRect(h, out rc)) { long a = (long)rc.Right * rc.Bottom; if (a > bestArea) { bestArea = a; best = h; } }
                    return true;
                }, IntPtr.Zero);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            _cachedRobloxHwnd = best; _lastEnumTick = Environment.TickCount; _hasEnumCache = true;
            return best;
        }

        private static string GetProcessImageNameFast(uint pid)
        {
            IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(512); uint sz = (uint)sb.Capacity;
                return (QueryFullProcessImageName(hProc, 0, sb, ref sz) && sz > 0) ? sb.ToString() : null;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return null; }
            finally { CloseHandle(hProc); }
        }

        public static bool IsRobloxClientWindow(IntPtr hWnd)
        {
            RECT rc;
            if (hWnd == IntPtr.Zero || !IsWindowVisible(hWnd) || IsIconic(hWnd) || !GetClientRect(hWnd, out rc) || rc.Right < 320 || rc.Bottom < 240) return false;
            var sb = new StringBuilder(256);
            GetClassName(hWnd, sb, 256);
            if (sb.ToString().IndexOf("WINDOWSCLIENT", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            sb.Clear(); GetWindowText(hWnd, sb, 256);
            if (sb.ToString().IndexOf("Roblox", StringComparison.OrdinalIgnoreCase) >= 0) return true;

            uint pid; GetWindowThreadProcessId(hWnd, out pid);
            if (pid == 0) return false;
            string pName = GetProcessImageNameFast(pid);
            return !string.IsNullOrEmpty(pName) && pName.IndexOf("RobloxPlayer", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   pName.IndexOf("Crash", StringComparison.OrdinalIgnoreCase) < 0 && pName.IndexOf("Installer", StringComparison.OrdinalIgnoreCase) < 0;
        }

        public static uint SamplePixelWithFallback(int screenX, int screenY, out string captureSource, string mode = "Auto", IntPtr rbxHwnd = default(IntPtr))
        {
            captureSource = "Unknown";
            IntPtr robloxHwnd = rbxHwnd != IntPtr.Zero ? rbxHwnd : FindRobloxClientHwnd();
            if (string.IsNullOrEmpty(mode)) mode = "Auto";

            if ((mode == "Auto" || mode.Equals("RobloxWindowDc", StringComparison.OrdinalIgnoreCase)) && robloxHwnd != IntPtr.Zero)
            {
                var pt = new POINT { X = screenX, Y = screenY }; RECT rc;
                if (ScreenToClient(robloxHwnd, ref pt) && GetClientRect(robloxHwnd, out rc) && pt.X >= 0 && pt.Y >= 0 && pt.X < rc.Right && pt.Y < rc.Bottom)
                {
                    IntPtr hdc = GetDC(robloxHwnd);
                    if (hdc != IntPtr.Zero)
                    {
                        try
                        {
                            uint px = GetPixel(hdc, pt.X, pt.Y);
                            if (px != 0xFFFFFFFF && px != 0) { captureSource = "Roblox Window DC"; return px; }
                            if (px != 0xFFFFFFFF && mode.Equals("RobloxWindowDc", StringComparison.OrdinalIgnoreCase)) { captureSource = "Roblox Window DC (Black)"; return px; }
                        }
                        finally { ReleaseDC(robloxHwnd, hdc); }
                    }
                }
            }

            if (mode == "Auto" || mode.Equals("DesktopDc", StringComparison.OrdinalIgnoreCase))
            {
                IntPtr hdc = GetDC(IntPtr.Zero);
                if (hdc != IntPtr.Zero)
                {
                    try
                    {
                        uint px = GetPixel(hdc, screenX, screenY);
                        if (px != 0xFFFFFFFF && (px != 0 || mode.Equals("DesktopDc", StringComparison.OrdinalIgnoreCase))) { captureSource = "Desktop DC"; return px; }
                    }
                    finally { ReleaseDC(IntPtr.Zero, hdc); }
                }
            }

            if (mode == "Auto" || mode.Equals("BitBltFallback", StringComparison.OrdinalIgnoreCase))
            {
                uint bltPx = SamplePixelBitBlt(screenX, screenY, robloxHwnd);
                if (bltPx != 0xFFFFFFFF && bltPx != 0) { captureSource = "BitBlt Fallback"; return bltPx; }
            }

            captureSource = robloxHwnd != IntPtr.Zero ? "Roblox Window DC" : "Desktop DC";
            return 0u;
        }

        public static uint SamplePixelBitBlt(int screenX, int screenY, IntPtr rbxHwnd)
        {
            IntPtr srcWnd = rbxHwnd, srcHdc = GetDC(srcWnd);
            if (srcHdc == IntPtr.Zero) { srcWnd = IntPtr.Zero; srcHdc = GetDC(IntPtr.Zero); }
            if (srcHdc == IntPtr.Zero) return 0xFFFFFFFF;
            IntPtr memDc = IntPtr.Zero, hBmp = IntPtr.Zero, oldBmp = IntPtr.Zero;
            try
            {
                if ((memDc = CreateCompatibleDC(srcHdc)) == IntPtr.Zero || (hBmp = CreateCompatibleBitmap(srcHdc, 1, 1)) == IntPtr.Zero) return 0xFFFFFFFF;
                oldBmp = SelectObject(memDc, hBmp);
                int sx = screenX, sy = screenY;
                if (srcWnd != IntPtr.Zero) { var pt = new POINT { X = screenX, Y = screenY }; ScreenToClient(srcWnd, ref pt); sx = pt.X; sy = pt.Y; }
                return BitBlt(memDc, 0, 0, 1, 1, srcHdc, sx, sy, SRCCOPY) ? GetPixel(memDc, 0, 0) : 0xFFFFFFFF;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return 0xFFFFFFFF; }
            finally
            {
                if (oldBmp != IntPtr.Zero) SelectObject(memDc, oldBmp);
                if (hBmp != IntPtr.Zero) DeleteObject(hBmp);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                ReleaseDC(srcWnd, srcHdc);
            }
        }

        public static uint SamplePixelPrintWindow(int screenX, int screenY, IntPtr rbxHwnd)
        {
            RECT rc;
            if (rbxHwnd == IntPtr.Zero || !GetClientRect(rbxHwnd, out rc) || rc.Right <= 0 || rc.Bottom <= 0) return 0xFFFFFFFF;
            var pt = new POINT { X = screenX, Y = screenY }; ScreenToClient(rbxHwnd, ref pt);
            if (pt.X < 0 || pt.Y < 0 || pt.X >= rc.Right || pt.Y >= rc.Bottom) return 0xFFFFFFFF;
            IntPtr wndDc = GetDC(rbxHwnd);
            if (wndDc == IntPtr.Zero) return 0xFFFFFFFF;
            IntPtr memDc = IntPtr.Zero, hBmp = IntPtr.Zero, oldBmp = IntPtr.Zero;
            try
            {
                if ((memDc = CreateCompatibleDC(wndDc)) == IntPtr.Zero || (hBmp = CreateCompatibleBitmap(wndDc, rc.Right, rc.Bottom)) == IntPtr.Zero) return 0xFFFFFFFF;
                oldBmp = SelectObject(memDc, hBmp);
                return PrintWindow(rbxHwnd, memDc, PW_RENDERFULLCONTENT) ? GetPixel(memDc, pt.X, pt.Y) : 0xFFFFFFFF;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return 0xFFFFFFFF; }
            finally
            {
                if (oldBmp != IntPtr.Zero) SelectObject(memDc, oldBmp);
                if (hBmp != IntPtr.Zero) DeleteObject(hBmp);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                ReleaseDC(rbxHwnd, wndDc);
            }
        }
    }
}
