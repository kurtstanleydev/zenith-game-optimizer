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
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("gdi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr hObject);

        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_LARGEICON = 0x000000000;
        private const int MaxIconCacheEntries = 128;
        private const int MaxResolvedCacheEntries = 256;

        private static readonly Regex InstallLocationRegex = new Regex(@"""InstallLocation""\s*:\s*""([^""]+)""", RegexOptions.Compiled);
        private static readonly Regex LaunchExecutableRegex = new Regex(@"""LaunchExecutable""\s*:\s*""([^""]+)""", RegexOptions.Compiled);
        private static readonly string[] CandidateSubfolders = new string[]
        {
            "bin", @"bin\win64", @"bin\x64", @"Binaries\Win64", @"Binaries\Win32", @"game\bin\win64", @"game\bin", "x64"
        };

        private static readonly Dictionary<string, ImageSource> _iconCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _resolvedPathCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object _iconCacheLock = new object();
        private static readonly object _shellIconLock = new object();

        public static void ClearCache()
        {
            lock (_iconCacheLock)
            {
                _iconCache.Clear();
                _resolvedPathCache.Clear();
            }
        }

        public static ImageSource Extract(string targetPath)
        {
            if (string.IsNullOrEmpty(targetPath)) return null;

            lock (_iconCacheLock)
            {
                ImageSource cached;
                if (_iconCache.TryGetValue(targetPath, out cached))
                {
                    return cached;
                }
            }

            try
            {
                string resolved = ResolveExecutablePath(targetPath);
                if (string.IsNullOrEmpty(resolved) || !File.Exists(resolved))
                {
                    lock (_iconCacheLock)
                    {
                        if (_iconCache.Count < MaxIconCacheEntries) _iconCache[targetPath] = null;
                    }
                    return null;
                }

                BitmapSource bs = ExtractViaShellIcon(resolved);
                if (bs == null)
                {
                    bs = ExtractViaAssociatedIconFallback(resolved);
                }

                if (bs != null && bs.CanFreeze && !bs.IsFrozen) bs.Freeze();

                lock (_iconCacheLock)
                {
                    if (_iconCache.Count >= MaxIconCacheEntries)
                    {
                        _iconCache.Clear();
                    }
                    _iconCache[targetPath] = bs;
                }
                return bs;
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[IconExtractor] Extract error: " + exDiag.Message);
            }

            return null;
        }

        private static BitmapSource ExtractViaShellIcon(string resolvedPath)
        {
            SHFILEINFO shinfo = new SHFILEINFO();
            IntPtr hIcon = IntPtr.Zero;
            try
            {
                IntPtr res;
                lock (_shellIconLock)
                {
                    res = SHGetFileInfo(resolvedPath, 0, ref shinfo, (uint)Marshal.SizeOf(shinfo), SHGFI_ICON | SHGFI_LARGEICON);
                }
                hIcon = shinfo.hIcon;
                if (res != IntPtr.Zero && hIcon != IntPtr.Zero)
                {
                    BitmapSource bs = Imaging.CreateBitmapSourceFromHIcon(
                        hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    if (bs != null && bs.CanFreeze) bs.Freeze();
                    return bs;
                }
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[IconExtractor] SHGetFileInfo error: " + exDiag.Message);
            }
            finally
            {
                if (hIcon != IntPtr.Zero)
                {
                    DestroyIcon(hIcon);
                }
            }
            return null;
        }

        private static BitmapSource ExtractViaAssociatedIconFallback(string resolvedPath)
        {
            try
            {
                using (System.Drawing.Icon icon = System.Drawing.Icon.ExtractAssociatedIcon(resolvedPath))
                {
                    if (icon == null) return null;
                    using (System.Drawing.Bitmap bmp = icon.ToBitmap())
                    {
                        IntPtr hBitmap = bmp.GetHbitmap();
                        try
                        {
                            BitmapSource bs = Imaging.CreateBitmapSourceFromHBitmap(
                                hBitmap,
                                IntPtr.Zero,
                                Int32Rect.Empty,
                                BitmapSizeOptions.FromEmptyOptions());
                            if (bs != null && bs.CanFreeze) bs.Freeze();
                            return bs;
                        }
                        finally
                        {
                            if (hBitmap != IntPtr.Zero)
                            {
                                DeleteObject(hBitmap);
                            }
                        }
                    }
                }
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[IconExtractor] Fallback extract error: " + exDiag.Message);
                return null;
            }
        }

        public static string ResolveExecutablePath(string detectedPath)
        {
            if (string.IsNullOrEmpty(detectedPath)) return null;

            lock (_iconCacheLock)
            {
                string cachedResolved;
                if (_resolvedPathCache.TryGetValue(detectedPath, out cachedResolved))
                {
                    return cachedResolved;
                }
            }

            string result = ResolveExecutablePathCore(detectedPath);

            lock (_iconCacheLock)
            {
                if (_resolvedPathCache.Count >= MaxResolvedCacheEntries)
                {
                    _resolvedPathCache.Clear();
                }
                _resolvedPathCache[detectedPath] = result;
            }

            return result;
        }

        private static string ResolveExecutablePathCore(string detectedPath)
        {
            try
            {
                if (!File.Exists(detectedPath)) return detectedPath;

                if (detectedPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || detectedPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    return detectedPath;
                }

                if (detectedPath.EndsWith(".acf", StringComparison.OrdinalIgnoreCase))
                {
                    string dir = Path.GetDirectoryName(detectedPath);
                    string installDir = null;
                    foreach (string line in File.ReadLines(detectedPath))
                    {
                        string trimmed = line.Trim();
                        if (trimmed.StartsWith("\"installdir\"", StringComparison.OrdinalIgnoreCase))
                        {
                            int q1 = trimmed.IndexOf('"', 12);
                            if (q1 >= 0)
                            {
                                int q2 = trimmed.IndexOf('"', q1 + 1);
                                if (q2 > q1)
                                {
                                    installDir = trimmed.Substring(q1 + 1, q2 - q1 - 1);
                                    break;
                                }
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(installDir) && dir != null)
                    {
                        string commonDir = Path.Combine(dir, "common", installDir);
                        if (Directory.Exists(commonDir))
                        {
                            string[] rootExes = Directory.GetFiles(commonDir, "*.exe", SearchOption.TopDirectoryOnly);
                            string candidate = FindBestExecutable(rootExes);
                            if (!string.IsNullOrEmpty(candidate)) return candidate;

                            for (int i = 0; i < CandidateSubfolders.Length; i++)
                            {
                                string subPath = Path.Combine(commonDir, CandidateSubfolders[i]);
                                if (Directory.Exists(subPath))
                                {
                                    string[] subExes = Directory.GetFiles(subPath, "*.exe", SearchOption.TopDirectoryOnly);
                                    candidate = FindBestExecutable(subExes);
                                    if (!string.IsNullOrEmpty(candidate)) return candidate;
                                }
                            }

                            try
                            {
                                foreach (string subDir in Directory.GetDirectories(commonDir))
                                {
                                    string dirName = Path.GetFileName(subDir);
                                    if (string.IsNullOrEmpty(dirName) ||
                                        dirName.StartsWith("_", StringComparison.Ordinal) ||
                                        dirName.IndexOf("redist", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        dirName.IndexOf("directx", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        dirName.IndexOf("support", StringComparison.OrdinalIgnoreCase) >= 0)
                                        continue;

                                    string[] subExes = Directory.GetFiles(subDir, "*.exe", SearchOption.TopDirectoryOnly);
                                    candidate = FindBestExecutable(subExes);
                                    if (!string.IsNullOrEmpty(candidate)) return candidate;
                                }
                            }
                            catch (Exception exDiag) { Debug.WriteLine("[IconExtractor] Subdir scan error: " + exDiag.Message); }
                        }
                    }
                }

                if (detectedPath.EndsWith(".item", StringComparison.OrdinalIgnoreCase))
                {
                    string json = File.ReadAllText(detectedPath);
                    Match mLoc = InstallLocationRegex.Match(json);
                    Match mExe = LaunchExecutableRegex.Match(json);
                    if (mLoc.Success && mExe.Success)
                    {
                        string exe = Path.Combine(mLoc.Groups[1].Value.Replace(@"\\", @"\"), mExe.Groups[1].Value.Replace(@"\\", @"\"));
                        if (File.Exists(exe)) return exe;
                    }
                }
            }
            catch (Exception exDiag) { Debug.WriteLine("[IconExtractor] ResolveExecutablePath error: " + exDiag.Message); }

            return detectedPath;
        }

        public static string FindBestExecutable(string[] exes)
        {
            if (exes == null || exes.Length == 0) return null;
            for (int i = 0; i < exes.Length; i++)
            {
                string fname = Path.GetFileName(exes[i]);
                if (string.IsNullOrEmpty(fname)) continue;
                if (fname.IndexOf("crash", StringComparison.OrdinalIgnoreCase) < 0 &&
                    fname.IndexOf("install", StringComparison.OrdinalIgnoreCase) < 0 &&
                    fname.IndexOf("setup", StringComparison.OrdinalIgnoreCase) < 0 &&
                    fname.IndexOf("update", StringComparison.OrdinalIgnoreCase) < 0 &&
                    fname.IndexOf("unitycrash", StringComparison.OrdinalIgnoreCase) < 0 &&
                    fname.IndexOf("redist", StringComparison.OrdinalIgnoreCase) < 0 &&
                    fname.IndexOf("unins", StringComparison.OrdinalIgnoreCase) < 0 &&
                    fname.IndexOf("launcher", StringComparison.OrdinalIgnoreCase) < 0 &&
                    fname.IndexOf("helper", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return exes[i];
                }
            }
            return exes[0];
        }
    }
}
