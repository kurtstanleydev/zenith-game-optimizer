using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ZenithOptimizer.Services
{
    public class TimerResolutionEngine : IDisposable
    {
        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern int NtQueryTimerResolution(out uint minResolution, out uint maxResolution, out uint currentResolution);

        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern int NtSetTimerResolution(uint desiredResolution, bool setResolution, out uint currentResolution);

        [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
        private static extern uint TimeBeginPeriod(uint uMilliseconds);

        [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
        private static extern uint TimeEndPeriod(uint uMilliseconds);

        private const uint TIMERR_NOERROR = 0;

        private static readonly object _timerLock = new object();
        private static bool _staticWinmmActive = false;
        private static bool _staticNtActive = false;
        private static uint _staticRequestedRes = 5000;

        private bool _winmmActive = false;
        private bool _ntActive = false;
        private uint _requestedRes = 5000;
        private bool _disposed = false;

        public bool IsHighResolutionActive
        {
            get
            {
                lock (_timerLock)
                {
                    return _winmmActive || _ntActive || _staticWinmmActive || _staticNtActive;
                }
            }
        }

        private static uint ComputeDesiredNtResolution()
        {
            try
            {
                uint minRes, maxRes, currRes;
                if (NtQueryTimerResolution(out minRes, out maxRes, out currRes) == 0 && maxRes > 0)
                {
                    return Math.Max(5000u, Math.Min(maxRes, 10000u));
                }
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[TimerResolution] Query desired res failed: " + exDiag.Message);
            }
            return 5000u;
        }

        public double GetCurrentResolutionMs()
        {
            try
            {
                uint minRes, maxRes, currRes;
                int status = NtQueryTimerResolution(out minRes, out maxRes, out currRes);
                if (status == 0 && currRes > 0)
                {
                    return Math.Round(currRes / 10000.0, 3);
                }
            }
            catch (Exception exDiag)
            {
                Debug.WriteLine("[TimerResolution] NtQueryTimerResolution failed: " + exDiag.Message);
            }
            return IsHighResolutionActive ? 0.500 : 15.625;
        }

        public bool EnableHighResolution()
        {
            lock (_timerLock)
            {
                if (_disposed) return false;
                if (_ntActive || _winmmActive) return true;

                bool acquiredWinmm = false;
                bool acquiredNt = false;
                uint desiredRes = ComputeDesiredNtResolution();

                try
                {
                    if (TimeBeginPeriod(1) == TIMERR_NOERROR)
                    {
                        acquiredWinmm = true;
                    }

                    uint currentRes;
                    int status = NtSetTimerResolution(desiredRes, true, out currentRes);
                    if (status == 0)
                    {
                        acquiredNt = true;
                    }

                    if (acquiredNt || (acquiredWinmm && currentRes <= 10000))
                    {
                        _winmmActive = acquiredWinmm;
                        _ntActive = acquiredNt;
                        _requestedRes = desiredRes;
                        return true;
                    }

                    // Roll back balanced winmm period if high-resolution acquisition failed
                    if (acquiredWinmm)
                    {
                        TimeEndPeriod(1);
                    }
                    return false;
                }
                catch (Exception exDiag)
                {
                    Debug.WriteLine("[TimerResolution] EnableHighResolution error: " + exDiag.Message);
                    if (acquiredNt)
                    {
                        try { uint dummy; NtSetTimerResolution(desiredRes, false, out dummy); }
                        catch (Exception exRb) { Debug.WriteLine("[TimerResolution] Rollback NtSet error: " + exRb.Message); }
                    }
                    if (acquiredWinmm)
                    {
                        try { TimeEndPeriod(1); }
                        catch (Exception exRb) { Debug.WriteLine("[TimerResolution] Rollback TimeEnd error: " + exRb.Message); }
                    }
                    return false;
                }
            }
        }

        public bool RestoreResolution()
        {
            lock (_timerLock)
            {
                bool ok = true;

                if (_ntActive)
                {
                    try
                    {
                        uint currentRes;
                        NtSetTimerResolution(_requestedRes, false, out currentRes);
                    }
                    catch (Exception exDiag)
                    {
                        Debug.WriteLine("[TimerResolution] Restore NtSet error: " + exDiag.Message);
                        ok = false;
                    }
                    finally
                    {
                        _ntActive = false;
                    }
                }

                if (_winmmActive)
                {
                    try
                    {
                        TimeEndPeriod(1);
                    }
                    catch (Exception exDiag)
                    {
                        Debug.WriteLine("[TimerResolution] Restore TimeEnd error: " + exDiag.Message);
                        ok = false;
                    }
                    finally
                    {
                        _winmmActive = false;
                    }
                }

                if (_staticNtActive)
                {
                    try
                    {
                        uint currentRes2;
                        NtSetTimerResolution(_staticRequestedRes, false, out currentRes2);
                    }
                    catch (Exception exDiag)
                    {
                        Debug.WriteLine("[TimerResolution] Restore static NtSet error: " + exDiag.Message);
                        ok = false;
                    }
                    finally
                    {
                        _staticNtActive = false;
                    }
                }

                if (_staticWinmmActive)
                {
                    try
                    {
                        TimeEndPeriod(1);
                    }
                    catch (Exception exDiag)
                    {
                        Debug.WriteLine("[TimerResolution] Restore static TimeEnd error: " + exDiag.Message);
                        ok = false;
                    }
                    finally
                    {
                        _staticWinmmActive = false;
                    }
                }

                return ok;
            }
        }

        public static bool EnforceMaxResolution()
        {
            lock (_timerLock)
            {
                if (_staticNtActive || _staticWinmmActive) return true;

                bool acquiredWinmm = false;
                bool acquiredNt = false;
                uint desiredRes = ComputeDesiredNtResolution();

                try
                {
                    if (TimeBeginPeriod(1) == TIMERR_NOERROR)
                    {
                        acquiredWinmm = true;
                    }

                    uint currentRes;
                    int status = NtSetTimerResolution(desiredRes, true, out currentRes);
                    if (status == 0)
                    {
                        acquiredNt = true;
                    }

                    if (acquiredNt || (acquiredWinmm && currentRes <= 10000))
                    {
                        _staticWinmmActive = acquiredWinmm;
                        _staticNtActive = acquiredNt;
                        _staticRequestedRes = desiredRes;
                        return true;
                    }

                    if (acquiredWinmm)
                    {
                        TimeEndPeriod(1);
                    }
                    return false;
                }
                catch (Exception exDiag)
                {
                    Debug.WriteLine("[TimerResolution] EnforceMaxResolution error: " + exDiag.Message);
                    if (acquiredNt)
                    {
                        try { uint dummy; NtSetTimerResolution(desiredRes, false, out dummy); }
                        catch (Exception exRb) { Debug.WriteLine("[TimerResolution] Static rollback NtSet error: " + exRb.Message); }
                    }
                    if (acquiredWinmm)
                    {
                        try { TimeEndPeriod(1); }
                        catch (Exception exRb) { Debug.WriteLine("[TimerResolution] Static rollback TimeEnd error: " + exRb.Message); }
                    }
                    return false;
                }
            }
        }

        public void Dispose()
        {
            lock (_timerLock)
            {
                _disposed = true;
            }
            RestoreResolution();
            GC.SuppressFinalize(this);
        }

        ~TimerResolutionEngine()
        {
            RestoreResolution();
        }
    }
}
