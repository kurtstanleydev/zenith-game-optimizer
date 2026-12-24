using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using ZenithOptimizer.UI;

namespace ZenithOptimizer.Services
{
    public class FpsMeterService : IDisposable
    {
        [DllImport("dwmapi.dll", PreserveSig = true)] private static extern int DwmFlush();
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll", SetLastError = true)] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern int GetDeviceCaps(IntPtr hdc, int nIndex);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern bool BitBlt(IntPtr hdcDest, int x, int y, int w, int h, IntPtr hdcSrc, int sx, int sy, uint rop);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern bool DeleteObject(IntPtr hObject);
        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")] private static extern uint TimeBeginPeriod(uint uMs);
        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")] private static extern uint TimeEndPeriod(uint uMs);

        private const int VREFRESH = 116, RingCapacity = 120;
        private const uint TIMERR_NOERROR = 0, SRCCOPY = 0x00CC0020;

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct BITMAPINFO { public int biSize, biWidth, biHeight; public short biPlanes, biBitCount; public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant; }

        private static FpsMeterService _instance;
        private static readonly object _syncRoot = new object();
        public static FpsMeterService Instance { get { if (_instance == null) lock (_syncRoot) { if (_instance == null) _instance = new FpsMeterService(); } return _instance; } }

        private Thread _meterThread;
        private DispatcherTimer _publishTimer;
        private ManualResetEventSlim _activeSignal = new ManualResetEventSlim(false);
        private readonly object _lifecycleLock = new object(), _intervalLock = new object();
        private readonly double[] _frameRing = new double[RingCapacity], _publishScratch = new double[RingCapacity];
        private int _ringHead, _ringCount;
        private double _monitorRefreshRate = 60.0, _smoothedFps = -1.0, _smoothedFrameTime = -1.0, _smoothedOnePercent = -1.0;
        private double _lastPubFps = -1.0, _lastPubFt = -1.0, _lastPubLow = -1.0;
        private volatile bool _isRunning, _isPaused;

        public bool IsRunning { get { return _isRunning; } }
        public bool IsPaused { get { return _isPaused; } }
        public double CurrentFps { get; private set; }
        public double AverageFps { get; private set; }
        public double OnePercentLowFps { get; private set; }
        public double FrameTimeMs { get; private set; }
        public double MonitorRefreshRate { get { return _monitorRefreshRate; } }
        public bool IsMultiQuadrantSamplingActive { get { return true; } }

        public event Action<double, double, double> OnFpsUpdated;

        public FpsMeterService()
        {
            DetectMonitorRefreshRate();
            CurrentFps = AverageFps = _smoothedFps = _monitorRefreshRate;
            OnePercentLowFps = _smoothedOnePercent = Math.Max(30.0, _monitorRefreshRate - 2.0);
            FrameTimeMs = _smoothedFrameTime = Math.Round(1000.0 / _monitorRefreshRate, 1);
        }

        public void Pause() { _isPaused = true; SignalWorker(false); SetPublishTimerEnabled(false); }
        public void Resume() { _isPaused = false; SignalWorker(true); if (_isRunning) SetPublishTimerEnabled(true); }

        private void SignalWorker(bool active)
        {
            var sig = _activeSignal;
            if (sig == null) return;
            try { if (active) sig.Set(); else sig.Reset(); } catch (ObjectDisposedException ex) { Debug.WriteLine(ex.Message); }
        }

        private void SetPublishTimerEnabled(bool enabled)
        {
            var timer = _publishTimer;
            if (timer == null) return;
            try
            {
                Action apply = () => { if (enabled && _isRunning && !_isPaused) timer.Start(); else timer.Stop(); };
                if (timer.Dispatcher != null && !timer.Dispatcher.CheckAccess())
                { if (!timer.Dispatcher.HasShutdownStarted && !timer.Dispatcher.HasShutdownFinished) timer.Dispatcher.BeginInvoke(apply); }
                else apply();
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private void DetectMonitorRefreshRate()
        {
            try
            {
                IntPtr hdc = GetDC(IntPtr.Zero);
                if (hdc != IntPtr.Zero)
                {
                    try { int hz = GetDeviceCaps(hdc, VREFRESH); if (hz >= 30 && hz <= 480) { _monitorRefreshRate = hz; return; } }
                    finally { ReleaseDC(IntPtr.Zero, hdc); }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            _monitorRefreshRate = 60.0;
        }

        public void Start()
        {
            lock (_lifecycleLock)
            {
                _isPaused = false;
                if (_activeSignal == null) _activeSignal = new ManualResetEventSlim(true); else SignalWorker(true);
                if (_isRunning) { SetPublishTimerEnabled(true); return; }

                DetectMonitorRefreshRate();
                _isRunning = true;
                lock (_intervalLock) { _ringHead = 0; _ringCount = 0; }
                _lastPubFps = -1.0;

                _meterThread = new Thread(MeterWorkerLoop) { IsBackground = true, Priority = ThreadPriority.BelowNormal, Name = "ZenithFpsMeterWorker" };
                _meterThread.Start();

                if (_publishTimer == null)
                {
                    _publishTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(300) };
                    _publishTimer.Tick += OnPublishTick;
                }
                SetPublishTimerEnabled(true);
            }
        }

        public void Stop()
        {
            Thread toJoin;
            lock (_lifecycleLock)
            {
                _isPaused = true;
                if (!_isRunning) { SetPublishTimerEnabled(false); return; }
                _isRunning = false; SetPublishTimerEnabled(false); SignalWorker(true);
                toJoin = _meterThread; _meterThread = null;
            }
            if (toJoin != null)
            {
                try { toJoin.Interrupt(); toJoin.Join(600); }
                catch (Exception ex) { Debug.WriteLine("[FpsMeter] Stop: " + ex.Message); }
            }
        }

        public void Toggle() { if (_isRunning) Stop(); else Start(); }

        private void RecordSample(double dt)
        {
            lock (_intervalLock)
            {
                _frameRing[_ringHead] = dt;
                _ringHead = (_ringHead + 1) % RingCapacity;
                if (_ringCount < RingCapacity) _ringCount++;
            }
        }

        private bool TrySampleForegroundWindow(IntPtr fgWnd, IntPtr memDc, IntPtr pBits, int[] pixelBuf, long freq, ref long lastFrameTicks, ref ulong lastHash)
        {
            RECT rc;
            if (!GetClientRect(fgWnd, out rc) || rc.Right < 100 || rc.Bottom < 100) return false;
            IntPtr fgDc = GetDC(fgWnd);
            if (fgDc == IntPtr.Zero) return false;
            try
            {
                int lx = Math.Max(0, (rc.Right * 25 / 100) - 8), rx = Math.Max(0, (rc.Right * 75 / 100) - 8);
                int ty = Math.Max(0, (rc.Bottom * 25 / 100) - 8), by = Math.Max(0, (rc.Bottom * 75 / 100) - 8);
                bool ok = BitBlt(memDc, 0, 0, 16, 16, fgDc, lx, ty, SRCCOPY) | BitBlt(memDc, 16, 0, 16, 16, fgDc, rx, ty, SRCCOPY)
                        | BitBlt(memDc, 32, 0, 16, 16, fgDc, lx, by, SRCCOPY) | BitBlt(memDc, 48, 0, 16, 16, fgDc, rx, by, SRCCOPY);
                if (!ok) return false;

                Marshal.Copy(pBits, pixelBuf, 0, 1024);
                ulong hash = 14695981039346656037UL;
                for (int i = 0; i < 1024; i++) { hash ^= (uint)pixelBuf[i]; hash *= 1099511628211UL; }

                long cur = Stopwatch.GetTimestamp();
                if (hash != lastHash)
                {
                    long delta = cur - lastFrameTicks; lastFrameTicks = cur; lastHash = hash;
                    if (delta > 0) { double dt = (double)delta / freq; if (dt >= 0.001 && dt <= 0.5) RecordSample(dt); }
                    return true;
                }
                double stall = (double)(cur - lastFrameTicks) / freq;
                if (stall > 0.040 && stall <= 0.6) { RecordSample(stall); lastFrameTicks = cur; return true; }
                return false;
            }
            finally { ReleaseDC(fgWnd, fgDc); }
        }

        private void MeterWorkerLoop()
        {
            long freq = Stopwatch.Frequency, lastTicks = Stopwatch.GetTimestamp(), lastFrameTicks = lastTicks;
            ulong lastHash = 0;
            IntPtr lastFg = IntPtr.Zero, memDc = IntPtr.Zero, hBmp = IntPtr.Zero, oldBmp = IntPtr.Zero, pBits = IntPtr.Zero;
            bool periodAcquired = false;
            int[] pixelBuf = new int[1024];

            try
            {
                memDc = CreateCompatibleDC(IntPtr.Zero);
                if (memDc != IntPtr.Zero)
                {
                    var bmi = new BITMAPINFO { biSize = Marshal.SizeOf(typeof(BITMAPINFO)), biWidth = 64, biHeight = -16, biPlanes = 1, biBitCount = 32 };
                    hBmp = CreateDIBSection(memDc, ref bmi, 0, out pBits, IntPtr.Zero, 0);
                    if (hBmp != IntPtr.Zero) oldBmp = SelectObject(memDc, hBmp);
                }

                while (_isRunning)
                {
                    try
                    {
                        if (_isPaused || !FpsMeterOverlay.Instance.IsVisible)
                        {
                            if (periodAcquired) { TimeEndPeriod(1); periodAcquired = false; }
                            var sig = _activeSignal;
                            if (_isPaused && sig != null) sig.Wait(); else Thread.Sleep(250);
                            lastTicks = lastFrameTicks = Stopwatch.GetTimestamp(); lastFg = IntPtr.Zero; lastHash = 0;
                            continue;
                        }
                        if (!periodAcquired) periodAcquired = (TimeBeginPeriod(1) == TIMERR_NOERROR);

                        IntPtr fg = GetForegroundWindow();
                        bool tracked = false;
                        if (fg != IntPtr.Zero && IsWindowVisible(fg) && !IsIconic(fg) && memDc != IntPtr.Zero && hBmp != IntPtr.Zero && pBits != IntPtr.Zero)
                        {
                            if (fg != lastFg) { lastFg = fg; lastHash = 0; lastFrameTicks = Stopwatch.GetTimestamp(); }
                            tracked = TrySampleForegroundWindow(fg, memDc, pBits, pixelBuf, freq, ref lastFrameTicks, ref lastHash);
                        }

                        if (!tracked)
                        {
                            int hr = DwmFlush();
                            long cur = Stopwatch.GetTimestamp(), delta = cur - lastTicks; lastTicks = cur;
                            if (hr == 0 && delta > 0) { double dt = (double)delta / freq; if (dt >= 0.0005 && dt <= 0.5) RecordSample(dt); }
                            else Thread.Sleep(Math.Max(1, (int)(1000.0 / Math.Max(30.0, _monitorRefreshRate))));
                        }
                        else Thread.Sleep(Math.Max(4, (int)(500.0 / Math.Max(60.0, _monitorRefreshRate))));
                    }
                    catch (ThreadInterruptedException) { break; }
                    catch (ObjectDisposedException) { break; }
                    catch (Exception ex) { Debug.WriteLine("[FpsMeter] Worker: " + ex.Message); Thread.Sleep(5); }
                }
            }
            finally
            {
                if (memDc != IntPtr.Zero && oldBmp != IntPtr.Zero) SelectObject(memDc, oldBmp);
                if (hBmp != IntPtr.Zero) DeleteObject(hBmp);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                if (periodAcquired) try { TimeEndPeriod(1); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
            }
        }

        private void OnPublishTick(object sender, EventArgs e)
        {
            if (_isPaused || !FpsMeterOverlay.Instance.IsVisible) return;
            int count;
            lock (_intervalLock)
            {
                count = _ringCount;
                if (count == 0) return;
                int start = (_ringHead - count + RingCapacity) % RingCapacity;
                for (int i = 0; i < count; i++) _publishScratch[i] = _frameRing[(start + i) % RingCapacity];
            }

            int recentCount = Math.Min(30, count), recentStart = count - recentCount;
            double sumAll = 0, sumRecent = 0, max1 = 0, max2 = 0;
            for (int i = 0; i < count; i++)
            {
                double v = _publishScratch[i]; sumAll += v;
                if (i >= recentStart) sumRecent += v;
                if (v >= max1) { max2 = max1; max1 = v; } else if (v > max2) max2 = v;
            }

            if (sumAll / count > 0.0001) AverageFps = Math.Round(count / sumAll, 0);
            double avgRecent = sumRecent / recentCount;
            if (avgRecent > 0.0001)
            {
                double tFps = 1.0 / avgRecent, tFt = avgRecent * 1000.0;
                _smoothedFps = _smoothedFps <= 0 ? tFps : (_smoothedFps * 0.65 + tFps * 0.35);
                _smoothedFrameTime = _smoothedFrameTime <= 0 ? tFt : (_smoothedFrameTime * 0.65 + tFt * 0.35);
                CurrentFps = Math.Round(_smoothedFps, 0); FrameTimeMs = Math.Round(_smoothedFrameTime, 1);
            }

            double slowest = ((int)Math.Floor(count * 0.99) >= count - 1) ? max1 : max2;
            double rawLow = slowest > 0 ? Math.Round(1.0 / slowest, 0) : CurrentFps;
            _smoothedOnePercent = _smoothedOnePercent <= 0 ? rawLow : (_smoothedOnePercent * 0.75 + rawLow * 0.25);
            OnePercentLowFps = Math.Min(CurrentFps, Math.Round(_smoothedOnePercent, 0));

            if (CurrentFps == _lastPubFps && FrameTimeMs == _lastPubFt && OnePercentLowFps == _lastPubLow) return;
            _lastPubFps = CurrentFps; _lastPubFt = FrameTimeMs; _lastPubLow = OnePercentLowFps;

            try { var h = OnFpsUpdated; if (h != null) h(CurrentFps, FrameTimeMs, OnePercentLowFps); }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        public void Dispose()
        {
            Stop();
            lock (_lifecycleLock)
            {
                if (_publishTimer != null) { try { _publishTimer.Stop(); _publishTimer.Tick -= OnPublishTick; } catch (Exception ex) { Debug.WriteLine(ex.Message); } _publishTimer = null; }
                if (_activeSignal != null) { try { _activeSignal.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } _activeSignal = null; }
            }
            lock (_intervalLock) { _ringHead = 0; _ringCount = 0; }
        }
    }
}
