using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ZenithOptimizer.Services.Launcher
{
    public static class IconExtractor
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon; public int iIcon; public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);
        [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("gdi32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteObject(IntPtr hObject);

        private const uint SHGFI_ICON = 0x100, SHGFI_LARGEICON = 0x0;
        private const int MaxIconCacheEntries = 128, MaxResolvedCacheEntries = 256;

        private static readonly Regex InstallLocationRegex = new Regex(@"""InstallLocation""\s*:\s*""([^""]+)""", RegexOptions.Compiled);
        private static readonly Regex LaunchExecutableRegex = new Regex(@"""LaunchExecutable""\s*:\s*""([^""]+)""", RegexOptions.Compiled);
        private static readonly string[] CandidateSubfolders = { "bin", @"bin\win64", @"bin\x64", @"Binaries\Win64", @"Binaries\Win32", @"game\bin\win64", @"game\bin", "x64" };
        private static readonly string[] ExcludedExeTokens = { "crash", "install", "setup", "update", "unitycrash", "redist", "unins", "launcher", "helper" };

        private static readonly Dictionary<string, ImageSource> _iconCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _resolvedPathCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object _iconCacheLock = new object(), _shellIconLock = new object();

        public static void ClearCache() { lock (_iconCacheLock) { _iconCache.Clear(); _resolvedPathCache.Clear(); } }

        public static ImageSource Extract(string targetPath)
        {
            if (string.IsNullOrEmpty(targetPath)) return null;
            lock (_iconCacheLock) { ImageSource cached; if (_iconCache.TryGetValue(targetPath, out cached)) return cached; }
            try
            {
                string resolved = ResolveExecutablePath(targetPath);
                if (string.IsNullOrEmpty(resolved) || !File.Exists(resolved))
                {
                    lock (_iconCacheLock) if (_iconCache.Count < MaxIconCacheEntries) _iconCache[targetPath] = null;
                    return null;
                }
                BitmapSource bs = ExtractViaShellIcon(resolved) ?? ExtractViaAssociatedIconFallback(resolved);
                if (bs != null && bs.CanFreeze && !bs.IsFrozen) bs.Freeze();
                lock (_iconCacheLock) { if (_iconCache.Count >= MaxIconCacheEntries) _iconCache.Clear(); _iconCache[targetPath] = bs; }
                return bs;
            }
            catch (Exception ex) { Debug.WriteLine("[IconExtractor] Extract: " + ex.Message); return null; }
        }

        private static BitmapSource ExtractViaShellIcon(string resolvedPath)
        {
            var shinfo = new SHFILEINFO();
            IntPtr hIcon = IntPtr.Zero;
            try
            {
                IntPtr res;
                lock (_shellIconLock) res = SHGetFileInfo(resolvedPath, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo), SHGFI_ICON | SHGFI_LARGEICON);
                hIcon = shinfo.hIcon;
                if (res != IntPtr.Zero && hIcon != IntPtr.Zero)
                {
                    BitmapSource bs = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    if (bs != null && bs.CanFreeze) bs.Freeze();
                    return bs;
                }
            }
            catch (Exception ex) { Debug.WriteLine("[IconExtractor] SHGetFileInfo: " + ex.Message); }
            finally { if (hIcon != IntPtr.Zero) DestroyIcon(hIcon); }
            return null;
        }

        private static BitmapSource ExtractViaAssociatedIconFallback(string resolvedPath)
        {
            try
            {
                using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(resolvedPath))
                {
                    if (icon == null) return null;
                    using (var bmp = icon.ToBitmap())
                    {
                        IntPtr hBmp = bmp.GetHbitmap();
                        try
                        {
                            BitmapSource bs = Imaging.CreateBitmapSourceFromHBitmap(hBmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                            if (bs != null && bs.CanFreeze) bs.Freeze();
                            return bs;
                        }
                        finally { if (hBmp != IntPtr.Zero) DeleteObject(hBmp); }
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine("[IconExtractor] Fallback: " + ex.Message); return null; }
        }

        public static string ResolveExecutablePath(string detectedPath)
        {
            if (string.IsNullOrEmpty(detectedPath)) return null;
            lock (_iconCacheLock) { string cached; if (_resolvedPathCache.TryGetValue(detectedPath, out cached)) return cached; }
            string result = ResolveExecutablePathCore(detectedPath);
            lock (_iconCacheLock) { if (_resolvedPathCache.Count >= MaxResolvedCacheEntries) _resolvedPathCache.Clear(); _resolvedPathCache[detectedPath] = result; }
            return result;
        }

        private static string ResolveExecutablePathCore(string detectedPath)
        {
            try
            {
                if (!File.Exists(detectedPath) || detectedPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || detectedPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    return detectedPath;

                if (detectedPath.EndsWith(".acf", StringComparison.OrdinalIgnoreCase))
                {
                    string dir = Path.GetDirectoryName(detectedPath), installDir = null;
                    foreach (string line in File.ReadLines(detectedPath))
                    {
                        string t = line.Trim();
                        if (!t.StartsWith("\"installdir\"", StringComparison.OrdinalIgnoreCase)) continue;
                        int q1 = t.IndexOf('"', 12), q2 = q1 >= 0 ? t.IndexOf('"', q1 + 1) : -1;
                        if (q2 > q1) { installDir = t.Substring(q1 + 1, q2 - q1 - 1); break; }
                    }
                    if (!string.IsNullOrEmpty(installDir) && dir != null)
                    {
                        string commonDir = Path.Combine(dir, "common", installDir);
                        if (Directory.Exists(commonDir))
                        {
                            string cand = FindBestExecutable(Directory.GetFiles(commonDir, "*.exe", SearchOption.TopDirectoryOnly));
                            if (!string.IsNullOrEmpty(cand)) return cand;
                            foreach (string sub in CandidateSubfolders)
                            {
                                string sp = Path.Combine(commonDir, sub);
                                if (Directory.Exists(sp) && !string.IsNullOrEmpty(cand = FindBestExecutable(Directory.GetFiles(sp, "*.exe", SearchOption.TopDirectoryOnly)))) return cand;
                            }
                            foreach (string sd in Directory.GetDirectories(commonDir))
                            {
                                string dn = Path.GetFileName(sd);
                                if (string.IsNullOrEmpty(dn) || dn.StartsWith("_", StringComparison.Ordinal) || dn.IndexOf("redist", StringComparison.OrdinalIgnoreCase) >= 0 || dn.IndexOf("directx", StringComparison.OrdinalIgnoreCase) >= 0 || dn.IndexOf("support", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                                if (!string.IsNullOrEmpty(cand = FindBestExecutable(Directory.GetFiles(sd, "*.exe", SearchOption.TopDirectoryOnly)))) return cand;
                            }
                        }
                    }
                }
                else if (detectedPath.EndsWith(".item", StringComparison.OrdinalIgnoreCase))
                {
                    string json = File.ReadAllText(detectedPath);
                    Match mLoc = InstallLocationRegex.Match(json), mExe = LaunchExecutableRegex.Match(json);
                    if (mLoc.Success && mExe.Success)
                    {
                        string exe = Path.Combine(mLoc.Groups[1].Value.Replace(@"\\", @"\"), mExe.Groups[1].Value.Replace(@"\\", @"\"));
                        if (File.Exists(exe)) return exe;
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine("[IconExtractor] Resolve: " + ex.Message); }
            return detectedPath;
        }

        public static string FindBestExecutable(string[] exes)
        {
            if (exes == null || exes.Length == 0) return null;
            foreach (string exe in exes)
            {
                string fname = Path.GetFileName(exe);
                if (string.IsNullOrEmpty(fname)) continue;
                bool excluded = false;
                foreach (string tok in ExcludedExeTokens) if (fname.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) { excluded = true; break; }
                if (!excluded) return exe;
            }
            return exes[0];
        }
    }
}
