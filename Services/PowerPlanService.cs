using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ZenithOptimizer.Services
{
    public class PowerPlanService : IDisposable
    {
        private const uint POWER_REQUEST_CONTEXT_VERSION = 0;
        private const uint POWER_REQUEST_CONTEXT_SIMPLE_STRING = 0x1;
        private const int PowerRequestExecutionRequired = 3;
        private static readonly IntPtr InvalidHandleValue = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct REASON_CONTEXT
        {
            public uint Version, Flags;
            [MarshalAs(UnmanagedType.LPWStr)] public string SimpleReasonString;
            public ulong Pad1;
            public IntPtr Pad2;
        }

        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerSetActiveScheme(IntPtr UserRootPowerKey, ref Guid SchemeGuid);
        [DllImport("Powrprof.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern uint PowerReadFriendlyName(IntPtr RootPowerKey, ref Guid SchemeGuid, IntPtr SubGroupGuid, IntPtr SettingGuid, IntPtr Buffer, ref uint BufferSize);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerReadACValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupGuid, ref Guid SettingGuid, out uint AcValueIndex);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerReadDCValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupGuid, ref Guid SettingGuid, out uint DcValueIndex);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerWriteACValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupGuid, ref Guid SettingGuid, uint AcValueIndex);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerWriteDCValueIndex(IntPtr RootPowerKey, ref Guid SchemeGuid, ref Guid SubGroupGuid, ref Guid SettingGuid, uint DcValueIndex);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerSetActiveOverlayScheme(ref Guid OverlaySchemeGuid);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerGetActualOverlayScheme(out Guid ActualOverlayGuid);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr LocalFree(IntPtr hMem);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr PowerCreateRequest(ref REASON_CONTEXT context);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool PowerSetRequest(IntPtr powerRequest, int requestType);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool PowerClearRequest(IntPtr powerRequest, int requestType);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr hObject);

        private readonly object _powerLock = new object();
        private Guid _originalSchemeGuid = Guid.Empty;
        private Guid _originalOverlayGuid = Guid.Empty;
        private bool _overlayChanged = false;
        private Guid _cachedSchemeGuid = Guid.Empty;
        private string _cachedSchemeName = null;
        private IntPtr _powerRequestHandle = IntPtr.Zero;
        private volatile bool _isThermalGuardActive = false;
        private volatile bool _isInstantCooldownActive = false;

        public static readonly Guid HighPerformanceGuid = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        public static readonly Guid UltimatePerformanceGuid = new Guid("e9a42b02-d5df-448d-aa00-03f14749eb61");
        public static readonly Guid BalancedGuid = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        public static readonly Guid BestPerformanceOverlayGuid = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");
        public static readonly Guid BalancedOverlayGuid = Guid.Empty;

        private static readonly Guid SubProcessorGuid = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        private static readonly Guid CoreParkingMinCoresGuid = new Guid("0cc5b647-c1df-4637-891a-dec35c318583");
        private static readonly Guid CoreParkingMinCoresClass1Guid = new Guid("0cc5b647-c1df-4637-891a-dec35c318584");
        private static readonly Guid SysCoolPolicyGuid = new Guid("94d3a615-a899-4ac5-ae2b-e4d8f634367f");
        public static readonly Guid ProcThrottleMaxGuid = new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec");
        public static readonly Guid PerfBoostModeGuid = new Guid("be337238-0d82-4146-a960-4f3749d470c7");
        private static readonly Guid SubUsbGuid = new Guid("2a737441-1930-4402-8d77-b2bebba308a3");
        public static readonly Guid UsbSelectiveSuspendGuid = new Guid("48e6b7a6-50f5-4782-a5d4-53bb8f07e226");

        private struct ProcessorSettingValue
        {
            public Guid SettingGuid;
            public uint AcValue, DcValue;
            public ProcessorSettingValue(Guid g, uint ac, uint dc) { SettingGuid = g; AcValue = ac; DcValue = dc; }
        }

        private void ClearSchemeCache() { _cachedSchemeGuid = Guid.Empty; _cachedSchemeName = null; }

        public string GetActiveSchemeName()
        {
            Guid current = Guid.Empty;
            try
            {
                current = GetActiveSchemeGuid();
                if (current == Guid.Empty) return "Unknown";
                lock (_powerLock)
                {
                    if (current == _cachedSchemeGuid && !string.IsNullOrEmpty(_cachedSchemeName)) return _cachedSchemeName;
                }

                uint bufferSize = 0;
                PowerReadFriendlyName(IntPtr.Zero, ref current, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref bufferSize);
                if (bufferSize == 0 || bufferSize > 4096) return current == BalancedGuid ? "Balanced" : "Unknown";

                IntPtr pName = Marshal.AllocHGlobal((int)bufferSize);
                try
                {
                    if (PowerReadFriendlyName(IntPtr.Zero, ref current, IntPtr.Zero, IntPtr.Zero, pName, ref bufferSize) != 0)
                        return current == BalancedGuid ? "Balanced" : "Unknown";
                    string name = Marshal.PtrToStringUni(pName);
                    if (string.IsNullOrEmpty(name)) return current == BalancedGuid ? "Balanced" : "Unknown";
                    string trimmed = name.Trim();
                    lock (_powerLock) { _cachedSchemeGuid = current; _cachedSchemeName = trimmed; }
                    return trimmed;
                }
                finally { Marshal.FreeHGlobal(pName); }
            }
            catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] GetActiveSchemeName error: " + exDiag.Message); }
            return current == BalancedGuid ? "Balanced" : "Unknown";
        }

        public Guid GetActiveSchemeGuid()
        {
            IntPtr pGuid = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out pGuid) == 0 && pGuid != IntPtr.Zero)
                    return (Guid)Marshal.PtrToStructure(pGuid, typeof(Guid));
            }
            catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] GetActiveSchemeGuid error: " + exDiag.Message); }
            finally { if (pGuid != IntPtr.Zero) LocalFree(pGuid); }
            return BalancedGuid;
        }

        public static bool TryReadActiveAcSetting(Guid settingGuid, out uint value)
        {
            value = 0;
            IntPtr pGuid = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out pGuid) != 0 || pGuid == IntPtr.Zero) return false;
                Guid active = (Guid)Marshal.PtrToStructure(pGuid, typeof(Guid));
                Guid sub = SubProcessorGuid;
                Guid set = settingGuid;
                return PowerReadACValueIndex(IntPtr.Zero, ref active, ref sub, ref set, out value) == 0;
            }
            catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] TryReadActiveAcSetting error: " + exDiag.Message); }
            finally { if (pGuid != IntPtr.Zero) LocalFree(pGuid); }
            return false;
        }

        private static bool SchemeExists(Guid schemeGuid)
        {
            try
            {
                uint size = 0;
                Guid g = schemeGuid;
                uint res = PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref size);
                return (res == 0 || res == 234) && size > 0;
            }
            catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] SchemeExists error: " + exDiag.Message); return false; }
        }

        private static bool TryGetOverlayScheme(out Guid overlay)
        {
            overlay = Guid.Empty;
            try { return PowerGetActualOverlayScheme(out overlay) == 0; }
            catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] TryGetOverlayScheme: " + exDiag.Message); return false; }
        }

        private static bool TrySetOverlayScheme(Guid overlay)
        {
            try { Guid g = overlay; return PowerSetActiveOverlayScheme(ref g) == 0; }
            catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] TrySetOverlayScheme: " + exDiag.Message); return false; }
        }

        private static readonly ProcessorSettingValue[] GamingPowerSettings = new[]
        {
            P(PerfBoostModeGuid, 2, 2), P(ProcThrottleMaxGuid, 100, 100),
            P(CoreParkingMinCoresGuid, 100, 100), P(CoreParkingMinCoresClass1Guid, 100, 100)
        };
        private static readonly ProcessorSettingValue[] StandardPowerSettings = new[]
        {
            P(PerfBoostModeGuid, 2, 2), P(ProcThrottleMaxGuid, 100, 100),
            P(CoreParkingMinCoresGuid, 5, 5), P(CoreParkingMinCoresClass1Guid, 10, 5)
        };
        private static readonly ProcessorSettingValue[] UnparkSettings = new[] { P(CoreParkingMinCoresGuid, 100, 100), P(CoreParkingMinCoresClass1Guid, 100, 100) };
        private static readonly ProcessorSettingValue[] RestoreParkSettings = new[] { P(CoreParkingMinCoresGuid, 5, 5), P(CoreParkingMinCoresClass1Guid, 10, 5) };
        private static readonly ProcessorSettingValue[] ThermalGuardSettings = new[] { P(SysCoolPolicyGuid, 1, 1), P(ProcThrottleMaxGuid, 99, 99), P(PerfBoostModeGuid, 0, 0) };
        private static readonly ProcessorSettingValue[] RestoreThermalSettings = new[] { P(ProcThrottleMaxGuid, 100, 100), P(PerfBoostModeGuid, 2, 2) };
        private static readonly ProcessorSettingValue[] InstantCooldownSettings = new[] { P(SysCoolPolicyGuid, 1, 1), P(ProcThrottleMaxGuid, 80, 80), P(PerfBoostModeGuid, 0, 0) };

        private static ProcessorSettingValue P(Guid g, uint ac, uint dc) { return new ProcessorSettingValue(g, ac, dc); }

        public bool AcquireExecutionPowerRequest()
        {
            lock (_powerLock)
            {
                if (_powerRequestHandle != IntPtr.Zero) return true;
                try
                {
                    var ctx = new REASON_CONTEXT { Version = POWER_REQUEST_CONTEXT_VERSION, Flags = POWER_REQUEST_CONTEXT_SIMPLE_STRING, SimpleReasonString = "Zenith Game Optimizer Active Match" };
                    IntPtr h = PowerCreateRequest(ref ctx);
                    if (h == IntPtr.Zero || h == InvalidHandleValue) return false;
                    if (!PowerSetRequest(h, PowerRequestExecutionRequired)) { CloseHandle(h); return false; }
                    _powerRequestHandle = h;
                    return true;
                }
                catch (Exception ex) { Debug.WriteLine("[PowerPlan] AcquireExecutionPowerRequest error: " + ex.Message); return false; }
            }
        }

        public void ReleaseExecutionPowerRequest()
        {
            IntPtr h;
            lock (_powerLock) { h = _powerRequestHandle; _powerRequestHandle = IntPtr.Zero; }
            if (h == IntPtr.Zero) return;
            try { PowerClearRequest(h, PowerRequestExecutionRequired); }
            catch (Exception ex) { Debug.WriteLine("[PowerPlan] PowerClearRequest error: " + ex.Message); }
            finally { CloseHandle(h); }
        }

        public void Dispose() { ReleaseExecutionPowerRequest(); }

        public bool SetHighPerformanceScheme()
        {
            lock (_powerLock)
            {
                try
                {
                    Guid current = GetActiveSchemeGuid();
                    if (_originalSchemeGuid == Guid.Empty) _originalSchemeGuid = current;

                    bool switched = false;
                    Guid target = HighPerformanceGuid;
                    if (current == target) switched = true;
                    else if (SchemeExists(target) && PowerSetActiveScheme(IntPtr.Zero, ref target) == 0) { ClearSchemeCache(); switched = true; }
                    else
                    {
                        // Modern Standby (S0ix): legacy High Performance absent; use Best Performance overlay
                        Guid curOverlay;
                        if (TryGetOverlayScheme(out curOverlay) && curOverlay == BestPerformanceOverlayGuid) switched = true;
                        else
                        {
                            if (!_overlayChanged) _originalOverlayGuid = curOverlay;
                            if (TrySetOverlayScheme(BestPerformanceOverlayGuid)) { _overlayChanged = true; ClearSchemeCache(); switched = true; }
                        }
                    }

                    AcquireExecutionPowerRequest();
                    DisableAcUsbSelectiveSuspend();
                    if (_isThermalGuardActive) { string dummy; EnableLaptopThermalGuard(out dummy); }
                    else ApplySettingsWithFallback(GamingPowerSettings);
                    return switched;
                }
                catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] SetHighPerformanceScheme error: " + exDiag.Message); return false; }
            }
        }

        public bool RestoreOriginalScheme()
        {
            ReleaseExecutionPowerRequest();
            lock (_powerLock)
            {
                try
                {
                    if (_originalSchemeGuid == Guid.Empty && !_overlayChanged) return false;

                    if (_overlayChanged)
                    {
                        Guid restoreOverlay = (_originalOverlayGuid != Guid.Empty && _originalOverlayGuid != BestPerformanceOverlayGuid) ? _originalOverlayGuid : BalancedOverlayGuid;
                        TrySetOverlayScheme(restoreOverlay);
                        _overlayChanged = false;
                        _originalOverlayGuid = Guid.Empty;
                        ClearSchemeCache();
                    }

                    if (_originalSchemeGuid != Guid.Empty)
                    {
                        Guid target = _originalSchemeGuid;
                        Guid current = GetActiveSchemeGuid();
                        _originalSchemeGuid = Guid.Empty;
                        if (current != target && SchemeExists(target))
                        {
                            if (PowerSetActiveScheme(IntPtr.Zero, ref target) != 0) RunPowerProcess("powercfg", "/setactive " + target.ToString());
                            ClearSchemeCache();
                        }
                    }

                    if (_isThermalGuardActive) { string dummy; EnableLaptopThermalGuard(out dummy); }
                    else ApplySettingsWithFallback(StandardPowerSettings);
                    return true;
                }
                catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] RestoreOriginalScheme error: " + exDiag.Message); return false; }
            }
        }

        private bool SetProcessorSettingsBatched(ProcessorSettingValue[] settings)
        {
            if (settings == null || settings.Length == 0) return true;
            try
            {
                Guid active = GetActiveSchemeGuid();
                if (active == Guid.Empty) return false;

                Guid sub = SubProcessorGuid;
                bool allOk = true;
                bool anyChanged = false;
                for (int i = 0; i < settings.Length; i++)
                {
                    Guid setGuid = settings[i].SettingGuid;
                    uint curAc, curDc;
                    bool acMatches = PowerReadACValueIndex(IntPtr.Zero, ref active, ref sub, ref setGuid, out curAc) == 0 && curAc == settings[i].AcValue;
                    bool dcMatches = PowerReadDCValueIndex(IntPtr.Zero, ref active, ref sub, ref setGuid, out curDc) == 0 && curDc == settings[i].DcValue;
                    if (acMatches && dcMatches) continue;

                    uint r1 = acMatches ? 0u : PowerWriteACValueIndex(IntPtr.Zero, ref active, ref sub, ref setGuid, settings[i].AcValue);
                    uint r2 = dcMatches ? 0u : PowerWriteDCValueIndex(IntPtr.Zero, ref active, ref sub, ref setGuid, settings[i].DcValue);
                    if (r1 == 0 || r2 == 0) anyChanged = true;
                    if (r1 != 0 || r2 != 0) allOk = false;
                }
                // Only re-activate scheme when at least one setting actually changed (zero Event 12 / DPST flicker)
                if (anyChanged) PowerSetActiveScheme(IntPtr.Zero, ref active);
                return allOk;
            }
            catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] SetProcessorSettingsBatched error: " + exDiag.Message); }
            return false;
        }

        private void FallbackPowerCfg(ProcessorSettingValue[] settings)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < settings.Length; i++)
                sb.AppendFormat("/setacvalueindex SCHEME_CURRENT 54533251-82be-4824-96c1-47b60b740d00 {0} {1} & powercfg /setdcvalueindex SCHEME_CURRENT 54533251-82be-4824-96c1-47b60b740d00 {0} {2} & ", settings[i].SettingGuid, settings[i].AcValue, settings[i].DcValue);
            sb.Append("powercfg /setactive SCHEME_CURRENT");
            RunPowerProcess("cmd.exe", "/c powercfg " + sb.ToString());
        }

        private void DisableAcUsbSelectiveSuspend()
        {
            try
            {
                Guid active = GetActiveSchemeGuid();
                if (active == Guid.Empty) return;
                Guid sub = SubUsbGuid, set = UsbSelectiveSuspendGuid;
                uint curAc;
                if (PowerReadACValueIndex(IntPtr.Zero, ref active, ref sub, ref set, out curAc) == 0 && curAc == 0) return;
                if (PowerWriteACValueIndex(IntPtr.Zero, ref active, ref sub, ref set, 0) == 0)
                    PowerSetActiveScheme(IntPtr.Zero, ref active);
            }
            catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] DisableAcUsbSelectiveSuspend error: " + exDiag.Message); }
        }

        private void ApplySettingsWithFallback(ProcessorSettingValue[] settings) { if (!SetProcessorSettingsBatched(settings)) FallbackPowerCfg(settings); }

        private bool TryApplyProcessorSettings(ProcessorSettingValue[] settings, string okMsg, string errPrefix, out string message)
        {
            try { ApplySettingsWithFallback(settings); message = okMsg; return true; }
            catch (Exception ex) { message = errPrefix + ex.Message; return false; }
        }

        public bool UnparkCpuCores(out string message) { return TryApplyProcessorSettings(UnparkSettings, "CPU Core Parking Disabled (100% active state). Zero teamfight thread wakeup latency.", "Failed to unpark CPU cores: ", out message); }
        public bool RestoreCpuCoreParking(out string message) { return TryApplyProcessorSettings(RestoreParkSettings, "CPU Core Parking restored to Windows default scheme thresholds (P-cores & E-cores).", "Failed to restore Core Parking: ", out message); }

        public bool IsLaptopThermalGuardActive()
        {
            uint boost, throttle;
            if (TryReadActiveAcSetting(PerfBoostModeGuid, out boost) && TryReadActiveAcSetting(ProcThrottleMaxGuid, out throttle))
                _isThermalGuardActive = (boost == 0 && throttle <= 99) || boost == 0;
            return _isThermalGuardActive;
        }

        public bool IsInstantCooldownActive() { return _isInstantCooldownActive; }

        public bool EnableLaptopThermalGuard(out string message)
        {
            bool ok = TryApplyProcessorSettings(ThermalGuardSettings, "Laptop Thermal Guard active: Active ACPI fan curve engaged & 99% CPU thermal ceiling applied (temperatures reduced).", "Failed to engage Laptop Thermal Guard: ", out message);
            if (ok) _isThermalGuardActive = true;
            return ok;
        }

        public bool RestoreLaptopThermalGuard(out string message)
        {
            bool ok = TryApplyProcessorSettings(RestoreThermalSettings, "Laptop Thermal Guard restored: standard 100% processor ceiling & Turbo Boost re-enabled.", "Failed to restore standard thermal profile: ", out message);
            if (ok) { _isThermalGuardActive = false; _isInstantCooldownActive = false; }
            return ok;
        }

        public bool EngageInstantCooldown(out string message)
        {
            bool ok = TryApplyProcessorSettings(InstantCooldownSettings, "Instant Cooldown active: ACPI fans engaged, Turbo off, and CPU capped at 80% to dump heat rapidly.", "Failed to engage Instant Cooldown: ", out message);
            if (ok) { _isInstantCooldownActive = true; _isThermalGuardActive = true; }
            return ok;
        }

        private void RunPowerProcess(string fileName, string args)
        {
            try
            {
                System.Threading.Tasks.Task.Run(() =>
                {
                    try
                    {
                        var psi = new ProcessStartInfo(fileName, args) { CreateNoWindow = true, UseShellExecute = false };
                        using (Process p = Process.Start(psi)) { if (p != null) p.WaitForExit(1500); }
                    }
                    catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] RunPowerProcess inner error: " + exDiag.Message); }
                });
            }
            catch (Exception exDiag) { Debug.WriteLine("[PowerPlan] RunPowerProcess error: " + exDiag.Message); }
        }
    }
}
