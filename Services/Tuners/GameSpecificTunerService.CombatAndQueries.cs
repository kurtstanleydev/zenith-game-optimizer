using System;
using ZenithOptimizer.Services.Tuners;

namespace ZenithOptimizer.Services
{
    public partial class GameSpecificTunerService
    {
        public bool SetProcessIoPriority(string exe, int io, out string m) { return ProcessTunerHelper.SetProcessIoPriority(exe, io, out m); }
        public bool DisableProcessPowerThrottling(string exe, out string m) { return ProcessTunerHelper.DisableProcessPowerThrottling(exe, out m); }
        public bool SetProcessPagePriority(string exe, int page, out string m) { return ProcessTunerHelper.SetProcessPagePriority(exe, page, out m); }
        public bool ConfigureDscpQoSPolicy(string pol, string exe, int dscp, out string m) { return ProcessTunerHelper.ConfigureDscpQoSPolicy(pol, exe, dscp, out m); }
        public bool ProtectWorkingSet(string proc, out string m) { return ProcessTunerHelper.ProtectWorkingSet(proc, out m); }
        public bool DisableUniversalStickyKeys(out string m) { return ProcessTunerHelper.DisableUniversalStickyKeys(out m); }
        public bool EnforceRawMouseInputPacing(out string m) { return ProcessTunerHelper.EnforceRawMouseInputPacing(out m); }
        public bool RestoreMouseInputPacing(out string m) { return ProcessTunerHelper.RestoreMouseInputPacing(out m); }
        public bool IsFsoBypassActive(string exe) { return TunerHelper.IsFsoBypassActive(exe); }
        public bool IsGpuPreferenceActive(string exe) { return TunerHelper.IsGpuPreferenceActive(exe); }
        public bool IsTimerResolutionActive()
        {
            return _timerEngine != null && _timerEngine.IsHighResolutionActive;
        }
        public bool IsRawMouseActive()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Mouse"))
                {
                    if (key != null)
                    {
                        object spd = key.GetValue("MouseSpeed");
                        if (spd != null && spd.ToString() == "0") return true;
                    }
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
            return false;
        }
        public bool VerifyHighPollingMouseBuffer(out string m) { return ProcessTunerHelper.EnforceRawMouseInputPacing(out m); }
    }
}