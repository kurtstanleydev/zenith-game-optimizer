using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using ZenithOptimizer.UI;

namespace ZenithOptimizer.Services
{
    /// <summary>
    /// High-precision, zero-drawback FPS and frametime telemetry service.
    /// Combines 4-quadrant foreground window motion tracking with DWM compositor fallback,
    /// EMA smoothing, zero per-tick allocations, and zero background burn when hidden.
    /// </summary>
    public class FpsMeterService : IDisposable
    {
        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmFlush();
        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern int GetDeviceCaps(IntPtr hdc, int nIndex);
        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight, IntPtr hdcSrc, int nXSrc, int nYSrc, uint dwRop);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);
        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);
        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
        private static extern uint TimeBeginPeriod(uint uMilliseconds);
        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
        private static extern uint TimeEndPeriod(uint uMilliseconds);

        private const int VREFRESH = 116;
        private const int RingCapacity = 120;
        private const uint TIMERR_NOERROR = 0;
        private const uint SRCCOPY = 0x00CC0020;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFO
        {
            public int biSize, biWidth, biHeight;
            public short biPlanes, biBitCount;
            public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
        }

        private static FpsMeterService _instance;
        private static readonly object _syncRoot = new object();

        public static FpsMeterService Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_syncRoot)
                    {
                        if (_instance == null) _instance = new FpsMeterService();
                    }
                }
                return _instance;
            }
        }

        private Thread _meterThread;
        private DispatcherTimer _publishTimer;
        private ManualResetEventSlim _activeSignal = new ManualResetEventSlim(false);
        private readonly object _lifecycleLock = new object();
        private readonly object _intervalLock = new object();

        // Pre-allocated ring buffer & scratchpad (zero per-sample / per-tick allocations)
        private readonly double[] _frameRing = new double[RingCapacity];
        private readonly double[] _publishScratch = new double[RingCapacity];
        private int _ringHead = 0;
        private int _ringCount = 0;

        private double _monitorRefreshRate = 60.0;
        private volatile bool _isRunning = false, _isPaused = false;
        private double _smoothedFps = -1.0, _smoothedFrameTime = -1.0, _smoothedOnePercent = -1.0;
        private double _lastPubFps = -1.0, _lastPubFt = -1.0, _lastPubLow = -1.0;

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
            CurrentFps = _monitorRefreshRate;
            AverageFps = _monitorRefreshRate;
            OnePercentLowFps = Math.Max(30.0, _monitorRefreshRate - 2.0);
            FrameTimeMs = Math.Round(1000.0 / _monitorRefreshRate, 1);
            _smoothedFps = _monitorRefreshRate;
            _smoothedFrameTime = FrameTimeMs;
            _smoothedOnePercent = OnePercentLowFps;
        }

        public void Pause()
        {
            _isPaused = true;
            SignalWorker(false);
            SetPublishTimerEnabled(false);
        }

        public void Resume()
        {
            _isPaused = false;
            SignalWorker(true);
            if (_isRunning) SetPublishTimerEnabled(true);
        }

        private void SignalWorker(bool active)
        {
            var signal = _activeSignal;
            if (signal == null) return;
            try
            {
                if (active) signal.Set();
                else signal.Reset();
            }
            catch (ObjectDisposedException exDiag) { Debug.WriteLine("[FpsMeter] Signal state error: " + exDiag.Message); }
        }

        private void SetPublishTimerEnabled(bool enabled)
        {
            var timer = _publishTimer;
            if (timer == null) return;
            try
            {
                Action apply = () =>
                {
                    if (enabled && _isRunning && !_isPaused) timer.Start();
                    else timer.Stop();
                };
                if (timer.Dispatcher != null && !timer.Dispatcher.CheckAccess())
                {
                    if (!timer.Dispatcher.HasShutdownStarted && !timer.Dispatcher.HasShutdownFinished)
                        timer.Dispatcher.BeginInvoke(apply);
                }
                else apply();
            }
            catch (Exception exDiag) { Debug.WriteLine("[FpsMeter] PublishTimer toggle error: " + exDiag.Message); }
        }

        private void DetectMonitorRefreshRate()
        {
            try
            {
                IntPtr hdc = GetDC(IntPtr.Zero);
                if (hdc != IntPtr.Zero)
                {
                    try
                    {
                        int hz = GetDeviceCaps(hdc, VREFRESH);
                        if (hz >= 30 && hz <= 480) { _monitorRefreshRate = hz; return; }
                    }
                    finally { ReleaseDC(IntPtr.Zero, hdc); }
                }
            }
            catch (Exception exDiag) { Debug.WriteLine("[FpsMeter] Refresh detect error: " + exDiag.Message); }
            _monitorRefreshRate = 60.0;
        }

        public void Start()
        {
            lock (_lifecycleLock)
            {
                _isPaused = false;
                if (_activeSignal == null) _activeSignal = new ManualResetEventSlim(true);
                else SignalWorker(true);

                if (_isRunning) { SetPublishTimerEnabled(true); return; }

                DetectMonitorRefreshRate();
                _isRunning = true;

                lock (_intervalLock) { _ringHead = 0; _ringCount = 0; }
                _lastPubFps = -1.0;

                _meterThread = new Thread(MeterWorkerLoop)
                {
                    IsBackground = true,
                    Priority = ThreadPriority.BelowNormal,
                    Name = "ZenithFpsMeterWorker"
                };
                _meterThread.Start();

                if (_publishTimer == null)
                {
                    _publishTimer = new DispatcherTimer(DispatcherPriority.Render);
                    _publishTimer.Interval = TimeSpan.FromMilliseconds(300);
                    _publishTimer.Tick += OnPublishTick;
                }
                SetPublishTimerEnabled(true);
            }
        }

        public void Stop()
        {
            Thread threadToJoin;
            lock (_lifecycleLock)
            {
                _isPaused = true;
                if (!_isRunning) { SetPublishTimerEnabled(false); return; }

                _isRunning = false;
                SetPublishTimerEnabled(false);
                SignalWorker(true);
                threadToJoin = _meterThread;
                _meterThread = null;
            }

            if (threadToJoin != null)
            {
                try
                {
                    threadToJoin.Interrupt();
                    if (!threadToJoin.Join(600))
                        Debug.WriteLine("[FpsMeter] Worker thread did not exit within 600ms timeout.");
                }
                catch (Exception exDiag) { Debug.WriteLine("[FpsMeter] Stop join error: " + exDiag.Message); }
            }
        }

        public void Toggle()
        {
            if (_isRunning) Stop();
            else Start();
        }

        private void RecordSample(double dt)
        {
            lock (_intervalLock)
            {
                _frameRing[_ringHead] = dt;
                _ringHead = (_ringHead + 1) % RingCapacity;
                if (_ringCount < RingCapacity) _ringCount++;
            }
        }

        private bool TrySampleForegroundWindow(IntPtr fgWnd, IntPtr memDc, IntPtr pBits, int[] pixelBuffer, long freq, ref long lastFrameTicks, ref ulong lastHash)
        {
            RECT rc;
            if (!GetClientRect(fgWnd, out rc) || rc.Right < 100 || rc.Bottom < 100) return false;

            IntPtr fgDc = GetDC(fgWnd);
            if (fgDc == IntPtr.Zero) return false;

            try
            {
                int leftX = Math.Max(0, (rc.Right * 25 / 100) - 8);
                int rightX = Math.Max(0, (rc.Right * 75 / 100) - 8);
                int topY = Math.Max(0, (rc.Bottom * 25 / 100) - 8);
                int botY = Math.Max(0, (rc.Bottom * 75 / 100) - 8);

                bool b0 = BitBlt(memDc, 0, 0, 16, 16, fgDc, leftX, topY, SRCCOPY);
                bool b1 = BitBlt(memDc, 16, 0, 16, 16, fgDc, rightX, topY, SRCCOPY);
                bool b2 = BitBlt(memDc, 32, 0, 16, 16, fgDc, leftX, botY, SRCCOPY);
                bool b3 = BitBlt(memDc, 48, 0, 16, 16, fgDc, rightX, botY, SRCCOPY);
                if (!b0 && !b1 && !b2 && !b3) return false;

                Marshal.Copy(pBits, pixelBuffer, 0, 1024);
                ulong hash = 14695981039346656037UL;
                for (int i = 0; i < 1024; i++)
                {
                    hash ^= (uint)pixelBuffer[i];
                    hash *= 1099511628211UL;
                }

                long curTicks = Stopwatch.GetTimestamp();
                if (hash != lastHash)
                {
                    long delta = curTicks - lastFrameTicks;
                    lastFrameTicks = curTicks;
                    lastHash = hash;
                    if (delta > 0)
                    {
                        double frameDt = (double)delta / freq;
                        if (frameDt >= 0.001 && frameDt <= 0.5) RecordSample(frameDt);
                    }
                    return true;
                }

                double stallDt = (double)(curTicks - lastFrameTicks) / freq;
                if (stallDt > 0.040 && stallDt <= 0.6)
                {
                    RecordSample(stallDt);
                    lastFrameTicks = curTicks;
                    return true;
                }
                return false;
            }
            finally { ReleaseDC(fgWnd, fgDc); }
        }

        private void MeterWorkerLoop()
        {
            long freq = Stopwatch.Frequency;
            long lastTicks = Stopwatch.GetTimestamp(), lastFrameTicks = lastTicks;
            ulong lastHash = 0;
            IntPtr lastFgWnd = IntPtr.Zero, memDc = IntPtr.Zero, hBmp = IntPtr.Zero, oldBmp = IntPtr.Zero, pBits = IntPtr.Zero;
            bool periodAcquired = false;
            int[] pixelBuffer = new int[1024];

            try
            {
                memDc = CreateCompatibleDC(IntPtr.Zero);
                if (memDc != IntPtr.Zero)
                {
                    BITMAPINFO bmi = new BITMAPINFO
                    {
                        biSize = Marshal.SizeOf(typeof(BITMAPINFO)),
                        biWidth = 64,
                        biHeight = -16,
                        biPlanes = 1,
                        biBitCount = 32
                    };
                    hBmp = CreateDIBSection(memDc, ref bmi, 0, out pBits, IntPtr.Zero, 0);
                    if (hBmp != IntPtr.Zero) oldBmp = SelectObject(memDc, hBmp);
                }

                while (_isRunning)
                {
                    try
                    {
                        if (_isPaused || !FpsMeterOverlay.Instance.IsVisible)
                        {
                            // Release 1ms timer quantum immediately while idle/hidden
                            if (periodAcquired)
                            {
                                TimeEndPeriod(1);
                                periodAcquired = false;
                            }
                            var signal = _activeSignal;
                            if (_isPaused && signal != null) signal.Wait();
                            else Thread.Sleep(250);
                            lastTicks = lastFrameTicks = Stopwatch.GetTimestamp();
                            lastFgWnd = IntPtr.Zero;
                            lastHash = 0;
                            continue;
                        }

                        if (!periodAcquired) periodAcquired = (TimeBeginPeriod(1) == TIMERR_NOERROR);

                        IntPtr fgWnd = GetForegroundWindow();
                        bool trackedViaWindow = false;
                        if (fgWnd != IntPtr.Zero && IsWindowVisible(fgWnd) && !IsIconic(fgWnd) &&
                            memDc != IntPtr.Zero && hBmp != IntPtr.Zero && pBits != IntPtr.Zero)
                        {
                            if (fgWnd != lastFgWnd)
                            {
                                lastFgWnd = fgWnd;
                                lastHash = 0;
                                lastFrameTicks = Stopwatch.GetTimestamp();
                            }
                            trackedViaWindow = TrySampleForegroundWindow(fgWnd, memDc, pBits, pixelBuffer, freq, ref lastFrameTicks, ref lastHash);
                        }

                        if (!trackedViaWindow)
                        {
                            int hr = DwmFlush();
                            long currentTicks = Stopwatch.GetTimestamp();
                            long deltaTicks = currentTicks - lastTicks;
                            lastTicks = currentTicks;
                            if (hr == 0 && deltaTicks > 0)
                            {
                                double dt = (double)deltaTicks / freq;
                                if (dt >= 0.0005 && dt <= 0.5) RecordSample(dt);
                            }
                            else Thread.Sleep(Math.Max(1, (int)(1000.0 / Math.Max(30.0, _monitorRefreshRate))));
                        }
                        else Thread.Sleep(Math.Max(4, (int)(500.0 / Math.Max(60.0, _monitorRefreshRate))));
                    }
                    catch (ThreadInterruptedException) { break; }
                    catch (ObjectDisposedException) { break; }
                    catch (Exception exDiag) { Debug.WriteLine("[FpsMeter] Worker error: " + exDiag.Message); Thread.Sleep(5); }
                }
            }
            finally
            {
                if (memDc != IntPtr.Zero && oldBmp != IntPtr.Zero) SelectObject(memDc, oldBmp);
                if (hBmp != IntPtr.Zero) DeleteObject(hBmp);
                if (memDc != IntPtr.Zero) DeleteDC(memDc);
                if (periodAcquired)
                {
                    try { TimeEndPeriod(1); }
                    catch (Exception exDiag) { Debug.WriteLine("[FpsMeter] TimeEndPeriod error: " + exDiag.Message); }
                }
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

            int recentCount = Math.Min(30, count);
            int recentStart = count - recentCount;
            double sumAll = 0.0, sumRecent = 0.0, max1 = 0.0, max2 = 0.0;
            for (int i = 0; i < count; i++)
            {
                double v = _publishScratch[i];
                sumAll += v;
                if (i >= recentStart) sumRecent += v;
                if (v >= max1) { max2 = max1; max1 = v; }
                else if (v > max2) { max2 = v; }
            }

            double avgAll = sumAll / count;
            if (avgAll > 0.0001) AverageFps = Math.Round(1.0 / avgAll, 0);

            double avgRecent = sumRecent / recentCount;
            if (avgRecent > 0.0001)
            {
                double targetFps = 1.0 / avgRecent;
                double targetFt = avgRecent * 1000.0;
                const double alpha = 0.35;
                _smoothedFps = (_smoothedFps <= 0.0) ? targetFps : (_smoothedFps * (1.0 - alpha)) + (targetFps * alpha);
                _smoothedFrameTime = (_smoothedFrameTime <= 0.0) ? targetFt : (_smoothedFrameTime * (1.0 - alpha)) + (targetFt * alpha);
                CurrentFps = Math.Round(_smoothedFps, 0);
                FrameTimeMs = Math.Round(_smoothedFrameTime, 1);
            }

            int p99Index = Math.Min(count - 1, (int)Math.Floor(count * 0.99));
            double slowestDt = (p99Index >= count - 1) ? max1 : max2;
            double rawOnePercent = slowestDt > 0 ? Math.Round(1.0 / slowestDt, 0) : CurrentFps;

            _smoothedOnePercent = (_smoothedOnePercent <= 0.0) ? rawOnePercent : (_smoothedOnePercent * 0.75) + (rawOnePercent * 0.25);
            OnePercentLowFps = Math.Min(CurrentFps, Math.Round(_smoothedOnePercent, 0));

            if (CurrentFps == _lastPubFps && FrameTimeMs == _lastPubFt && OnePercentLowFps == _lastPubLow) return;
            _lastPubFps = CurrentFps; _lastPubFt = FrameTimeMs; _lastPubLow = OnePercentLowFps;

            try
            {
                var handler = OnFpsUpdated;
                if (handler != null) handler(CurrentFps, FrameTimeMs, OnePercentLowFps);
            }
            catch (Exception exDiag) { Debug.WriteLine("[FpsMeter] OnFpsUpdated error: " + exDiag.Message); }
        }

        public void Dispose()
        {
            Stop();
            lock (_lifecycleLock)
            {
                if (_publishTimer != null)
                {
                    try { _publishTimer.Stop(); _publishTimer.Tick -= OnPublishTick; }
                    catch (Exception exDiag) { Debug.WriteLine("[FpsMeter] PublishTimer dispose error: " + exDiag.Message); }
                    _publishTimer = null;
                }
                if (_activeSignal != null)
                {
                    try { _activeSignal.Dispose(); }
                    catch (Exception exDiag) { Debug.WriteLine("[FpsMeter] Signal dispose error: " + exDiag.Message); }
                    _activeSignal = null;
                }
            }
            lock (_intervalLock) { _ringHead = 0; _ringCount = 0; }
        }
    }
}
