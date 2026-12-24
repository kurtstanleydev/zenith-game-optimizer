using System;
using System.Diagnostics;
using System.IO;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;

namespace ZenithOptimizer
{
    public partial class App : Application
    {
        private const string MutexName = @"Local\ZenithGameOptimizer_SingleInstance_Mutex";
        private const string EventName = @"Local\ZenithGameOptimizer_ShowWindow_Event";
        public const string ShowWindowMessageName = "ZenithGameOptimizer_ShowWindow_Message";
        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);
        private const int ASFW_ANY = -1, SW_SHOW = 5, SW_RESTORE = 9;

        private static Mutex _singleInstanceMutex;
        private static bool _ownsMutex;
        private static EventWaitHandle _showWindowEvent;
        private static RegisteredWaitHandle _registeredWaitHandle;
        private static readonly object _errorLogLock = new object();

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)] public static extern uint RegisterWindowMessage(string lpString);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool AllowSetForegroundWindow(int dwProcessId);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("shell32.dll", SetLastError = true)] private static extern int SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string AppID);

        private static string ErrorLogPath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZenithOptimizer");
                try { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                return Path.Combine(dir, "error.log");
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            try
            {
                string jitDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"ZenithOptimizer\JitProfile");
                if (!Directory.Exists(jitDir)) Directory.CreateDirectory(jitDir);
                ProfileOptimization.SetProfileRoot(jitDir);
                ProfileOptimization.StartProfile("Zenith.startup.profile");
            }
            catch (Exception ex) { Debug.WriteLine("[App] ProfileOptimization: " + ex.Message); }

            try { ResourceAssembly = typeof(App).Assembly; } catch (Exception ex) { Debug.WriteLine(ex.Message); }
            try { SetCurrentProcessExplicitAppUserModelID("Zenith.GameOptimizer.Pro.v2"); } catch (Exception ex) { Debug.WriteLine(ex.Message); }

            bool createdNew;
            try { _singleInstanceMutex = new Mutex(true, MutexName, out createdNew); _ownsMutex = createdNew; }
            catch (AbandonedMutexException) { createdNew = _ownsMutex = true; }
            catch (Exception ex) { Debug.WriteLine(ex.Message); createdNew = _ownsMutex = false; }

            if (!createdNew)
            {
                bool restored = false;
                try
                {
                    AllowSetForegroundWindow(ASFW_ANY);
                    PostMessage(HWND_BROADCAST, RegisterWindowMessage(ShowWindowMessageName), IntPtr.Zero, IntPtr.Zero);
                    EventWaitHandle evt;
                    if (EventWaitHandle.TryOpenExisting(EventName, out evt)) using (evt) { evt.Set(); }
                    for (int attempt = 0; attempt < 7 && !restored; attempt++)
                    {
                        if (attempt > 0) Thread.Sleep(50);
                        restored = BringExistingInstanceToFront();
                    }
                }
                catch (Exception ex) { Debug.WriteLine("[App] Restore existing: " + ex.Message); }

                if (restored)
                {
                    if (_singleInstanceMutex != null) { try { _singleInstanceMutex.Close(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } _singleInstanceMutex = null; }
                    Environment.Exit(0);
                    return;
                }

                // Self-heal headless zombie process holding mutex
                try
                {
                    using (Process cur = Process.GetCurrentProcess())
                        foreach (Process p in Process.GetProcessesByName(cur.ProcessName))
                        {
                            try { if (p.Id != cur.Id) { p.Kill(); p.WaitForExit(800); } }
                            catch (Exception ex) { Debug.WriteLine(ex.Message); }
                            finally { p.Dispose(); }
                        }
                    if (_singleInstanceMutex != null) { try { _singleInstanceMutex.Close(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } _singleInstanceMutex = null; }
                    try { _singleInstanceMutex = new Mutex(true, MutexName, out createdNew); _ownsMutex = createdNew; }
                    catch (AbandonedMutexException) { _ownsMutex = true; }
                }
                catch (Exception ex) { Debug.WriteLine("[App] Zombie recovery: " + ex.Message); }
            }

            try
            {
                _showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
                _registeredWaitHandle = ThreadPool.RegisterWaitForSingleObject(_showWindowEvent, (state, timedOut) =>
                {
                    if (Current != null && Current.Dispatcher != null)
                        Current.Dispatcher.BeginInvoke((Action)(() =>
                        {
                            MainWindow mw = Current.MainWindow as MainWindow;
                            if (mw == null) foreach (Window w in Current.Windows) if (w is MainWindow) { mw = (MainWindow)w; break; }
                            if (mw != null) mw.RestoreFromTray();
                            else { mw = new MainWindow(); Current.MainWindow = mw; mw.Show(); }
                        }));
                }, null, -1, false);
            }
            catch (Exception ex) { Debug.WriteLine("[App] ShowWindowEvent: " + ex.Message); }

            AppDomain.CurrentDomain.UnhandledException += (s, args) => LogFatalError("[AppDomain] " + args.ExceptionObject);
            DispatcherUnhandledException += (s, args) => { LogFatalError("[Dispatcher] " + args.Exception); args.Handled = true; };
            base.OnStartup(e);
        }

        private static void LogFatalError(string entry)
        {
            try { lock (_errorLogLock) File.AppendAllText(ErrorLogPath, string.Format("[{0}] {1}\r\n", DateTime.Now, entry)); }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                if (_registeredWaitHandle != null) { _registeredWaitHandle.Unregister(null); _registeredWaitHandle = null; }
                if (_showWindowEvent != null) { _showWindowEvent.Close(); _showWindowEvent = null; }
                if (_singleInstanceMutex != null)
                {
                    if (_ownsMutex) { try { _singleInstanceMutex.ReleaseMutex(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } _ownsMutex = false; }
                    _singleInstanceMutex.Close(); _singleInstanceMutex = null;
                }
            }
            catch (Exception ex) { Debug.WriteLine("[App] OnExit: " + ex.Message); }
            base.OnExit(e);
        }

        private static bool BringExistingInstanceToFront()
        {
            try
            {
                using (Process current = Process.GetCurrentProcess())
                    foreach (Process proc in Process.GetProcessesByName(current.ProcessName))
                    {
                        try
                        {
                            if (proc.Id == current.Id) continue;
                            if (!proc.Responding) { try { proc.Kill(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } continue; }
                            AllowSetForegroundWindow(proc.Id);
                            IntPtr hwnd = proc.MainWindowHandle;
                            if (hwnd == IntPtr.Zero)
                            {
                                uint targetPid = (uint)proc.Id;
                                EnumWindows((h, lp) =>
                                {
                                    uint pid; GetWindowThreadProcessId(h, out pid);
                                    if (pid == targetPid)
                                    {
                                        var sb = new StringBuilder(256); GetWindowText(h, sb, 256);
                                        if (sb.ToString().IndexOf("Zenith", StringComparison.OrdinalIgnoreCase) >= 0) { hwnd = h; return false; }
                                    }
                                    return true;
                                }, IntPtr.Zero);
                            }
                            if (hwnd != IntPtr.Zero)
                            {
                                ShowWindow(hwnd, SW_SHOW); ShowWindow(hwnd, SW_RESTORE); SetForegroundWindow(hwnd);
                                return true;
                            }
                        }
                        finally { proc.Dispose(); }
                    }
            }
            catch (Exception ex) { Debug.WriteLine("[App] BringExistingInstanceToFront: " + ex.Message); }
            return false;
        }
    }
}
