using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ZenithOptimizer.Services
{
    public class TimerResolutionEngine : IDisposable
    {
        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern int NtQueryTimerResolution(out uint minRes, out uint maxRes, out uint currRes);
        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern int NtSetTimerResolution(uint desiredRes, bool setRes, out uint currRes);
        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
        private static extern uint TimeBeginPeriod(uint uMilliseconds);
        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
        private static extern uint TimeEndPeriod(uint uMilliseconds);

        private const uint TIMERR_NOERROR = 0;
        private static readonly object _timerLock = new object();
        private static bool _staticWinmmActive, _staticNtActive;
        private static uint _staticRequestedRes = 5000;

        private bool _winmmActive, _ntActive, _disposed;
        private uint _requestedRes = 5000;

        public bool IsHighResolutionActive
        {
            get { lock (_timerLock) { return _winmmActive || _ntActive || _staticWinmmActive || _staticNtActive; } }
        }

        private static uint ComputeDesiredNtResolution()
        {
            try
            {
                uint minRes, maxRes, currRes;
                if (NtQueryTimerResolution(out minRes, out maxRes, out currRes) == 0 && maxRes > 0)
                    return Math.Max(5000u, Math.Min(maxRes, 10000u));
            }
            catch (Exception ex) { Debug.WriteLine("[TimerResolution] Query: " + ex.Message); }
            return 5000u;
        }

        public double GetCurrentResolutionMs()
        {
            try
            {
                uint minRes, maxRes, currRes;
                if (NtQueryTimerResolution(out minRes, out maxRes, out currRes) == 0 && currRes > 0)
                    return Math.Round(currRes / 10000.0, 3);
            }
            catch (Exception ex) { Debug.WriteLine("[TimerResolution] QueryMs: " + ex.Message); }
            return IsHighResolutionActive ? 0.500 : 15.625;
        }

        private static bool AcquireLocked(ref bool winmmActive, ref bool ntActive, ref uint requestedRes)
        {
            if (ntActive || winmmActive) return true;
            bool gotWinmm = false, gotNt = false;
            uint desired = ComputeDesiredNtResolution();
            try
            {
                gotWinmm = (TimeBeginPeriod(1) == TIMERR_NOERROR);
                uint currentRes;
                gotNt = (NtSetTimerResolution(desired, true, out currentRes) == 0);
                if (gotNt || (gotWinmm && currentRes <= 10000))
                {
                    winmmActive = gotWinmm; ntActive = gotNt; requestedRes = desired;
                    return true;
                }
                if (gotWinmm) TimeEndPeriod(1);
                return false;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[TimerResolution] Acquire error: " + ex.Message);
                if (gotNt) { try { uint d; NtSetTimerResolution(desired, false, out d); } catch (Exception r) { Debug.WriteLine(r.Message); } }
                if (gotWinmm) { try { TimeEndPeriod(1); } catch (Exception r) { Debug.WriteLine(r.Message); } }
                return false;
            }
        }

        private static bool ReleaseLocked(ref bool winmmActive, ref bool ntActive, uint requestedRes)
        {
            bool ok = true;
            if (ntActive)
            {
                try { uint d; NtSetTimerResolution(requestedRes, false, out d); }
                catch (Exception ex) { Debug.WriteLine("[TimerResolution] Release Nt: " + ex.Message); ok = false; }
                finally { ntActive = false; }
            }
            if (winmmActive)
            {
                try { TimeEndPeriod(1); }
                catch (Exception ex) { Debug.WriteLine("[TimerResolution] Release Winmm: " + ex.Message); ok = false; }
                finally { winmmActive = false; }
            }
            return ok;
        }

        public bool EnableHighResolution()
        {
            lock (_timerLock) { return !_disposed && AcquireLocked(ref _winmmActive, ref _ntActive, ref _requestedRes); }
        }

        public static bool EnforceMaxResolution()
        {
            lock (_timerLock) { return AcquireLocked(ref _staticWinmmActive, ref _staticNtActive, ref _staticRequestedRes); }
        }

        public bool RestoreResolution()
        {
            lock (_timerLock)
            {
                bool a = ReleaseLocked(ref _winmmActive, ref _ntActive, _requestedRes);
                bool b = ReleaseLocked(ref _staticWinmmActive, ref _staticNtActive, _staticRequestedRes);
                return a && b;
            }
        }

        public void Dispose()
        {
            lock (_timerLock) { _disposed = true; }
            RestoreResolution();
            GC.SuppressFinalize(this);
        }

        ~TimerResolutionEngine() { RestoreResolution(); }
    }
}
