using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace ZenithOptimizer.Services
{
    public class PowerPlanService : IDisposable
    {
        private const uint POWER_REQUEST_CONTEXT_VERSION = 0, POWER_REQUEST_CONTEXT_SIMPLE_STRING = 0x1;
        private const int PowerRequestExecutionRequired = 3;
        private static readonly IntPtr InvalidHandleValue = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct REASON_CONTEXT { public uint Version, Flags; [MarshalAs(UnmanagedType.LPWStr)] public string SimpleReasonString; public ulong Pad1; public IntPtr Pad2; }

        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerGetActiveScheme(IntPtr Root, out IntPtr ActivePolicyGuid);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerSetActiveScheme(IntPtr Root, ref Guid SchemeGuid);
        [DllImport("Powrprof.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern uint PowerReadFriendlyName(IntPtr Root, ref Guid SchemeGuid, IntPtr Sub, IntPtr Set, IntPtr Buf, ref uint BufSize);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerReadACValueIndex(IntPtr Root, ref Guid Scheme, ref Guid Sub, ref Guid Set, out uint Ac);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerReadDCValueIndex(IntPtr Root, ref Guid Scheme, ref Guid Sub, ref Guid Set, out uint Dc);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerWriteACValueIndex(IntPtr Root, ref Guid Scheme, ref Guid Sub, ref Guid Set, uint Ac);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerWriteDCValueIndex(IntPtr Root, ref Guid Scheme, ref Guid Sub, ref Guid Set, uint Dc);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerSetActiveOverlayScheme(ref Guid OverlayGuid);
        [DllImport("Powrprof.dll", SetLastError = true)] private static extern uint PowerGetActualOverlayScheme(out Guid ActualOverlayGuid);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr LocalFree(IntPtr hMem);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern IntPtr PowerCreateRequest(ref REASON_CONTEXT context);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool PowerSetRequest(IntPtr h, int type);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool PowerClearRequest(IntPtr h, int type);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr h);

        private readonly object _powerLock = new object();
        private Guid _originalSchemeGuid = Guid.Empty, _originalOverlayGuid = Guid.Empty, _cachedSchemeGuid = Guid.Empty;
        private bool _overlayChanged;
        private string _cachedSchemeName;
        private IntPtr _powerRequestHandle = IntPtr.Zero;
        private volatile bool _isThermalGuardActive, _isInstantCooldownActive;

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

        private struct ProcSet { public Guid G; public uint Ac, Dc; public ProcSet(Guid g, uint ac, uint dc) { G = g; Ac = ac; Dc = dc; } }
        private static ProcSet P(Guid g, uint ac, uint dc) { return new ProcSet(g, ac, dc); }
        private static readonly ProcSet[] GamingSet = { P(PerfBoostModeGuid, 2, 2), P(ProcThrottleMaxGuid, 100, 100), P(CoreParkingMinCoresGuid, 100, 100), P(CoreParkingMinCoresClass1Guid, 100, 100) };
        private static readonly ProcSet[] StandardSet = { P(PerfBoostModeGuid, 2, 2), P(ProcThrottleMaxGuid, 100, 100), P(CoreParkingMinCoresGuid, 5, 5), P(CoreParkingMinCoresClass1Guid, 10, 5) };
        private static readonly ProcSet[] UnparkSet = { P(CoreParkingMinCoresGuid, 100, 100), P(CoreParkingMinCoresClass1Guid, 100, 100) };
        private static readonly ProcSet[] RestoreParkSet = { P(CoreParkingMinCoresGuid, 5, 5), P(CoreParkingMinCoresClass1Guid, 10, 5) };
        private static readonly ProcSet[] ThermalSet = { P(SysCoolPolicyGuid, 1, 1), P(ProcThrottleMaxGuid, 99, 99), P(PerfBoostModeGuid, 0, 0) };
        private static readonly ProcSet[] RestoreThermalSet = { P(ProcThrottleMaxGuid, 100, 100), P(PerfBoostModeGuid, 2, 2) };
        private static readonly ProcSet[] CooldownSet = { P(SysCoolPolicyGuid, 1, 1), P(ProcThrottleMaxGuid, 80, 80), P(PerfBoostModeGuid, 0, 0) };

        private void ClearSchemeCache() { _cachedSchemeGuid = Guid.Empty; _cachedSchemeName = null; }

        public Guid GetActiveSchemeGuid()
        {
            IntPtr pGuid = IntPtr.Zero;
            try { if (PowerGetActiveScheme(IntPtr.Zero, out pGuid) == 0 && pGuid != IntPtr.Zero) return (Guid)Marshal.PtrToStructure(pGuid, typeof(Guid)); }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            finally { if (pGuid != IntPtr.Zero) LocalFree(pGuid); }
            return BalancedGuid;
        }

        public string GetActiveSchemeName()
        {
            Guid cur = GetActiveSchemeGuid();
            if (cur == Guid.Empty) return "Unknown";
            lock (_powerLock) if (cur == _cachedSchemeGuid && !string.IsNullOrEmpty(_cachedSchemeName)) return _cachedSchemeName;
            try
            {
                uint sz = 0; PowerReadFriendlyName(IntPtr.Zero, ref cur, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref sz);
                if (sz > 0 && sz <= 4096)
                {
                    IntPtr buf = Marshal.AllocHGlobal((int)sz);
                    try
                    {
                        if (PowerReadFriendlyName(IntPtr.Zero, ref cur, IntPtr.Zero, IntPtr.Zero, buf, ref sz) == 0)
                        {
                            string name = (Marshal.PtrToStringUni(buf) ?? "").Trim();
                            if (!string.IsNullOrEmpty(name)) { lock (_powerLock) { _cachedSchemeGuid = cur; _cachedSchemeName = name; } return name; }
                        }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return cur == BalancedGuid ? "Balanced" : "Unknown";
        }

        public static bool TryReadActiveAcSetting(Guid settingGuid, out uint value)
        {
            value = 0; IntPtr pGuid = IntPtr.Zero;
            try
            {
                if (PowerGetActiveScheme(IntPtr.Zero, out pGuid) != 0 || pGuid == IntPtr.Zero) return false;
                Guid act = (Guid)Marshal.PtrToStructure(pGuid, typeof(Guid)), sub = SubProcessorGuid, set = settingGuid;
                return PowerReadACValueIndex(IntPtr.Zero, ref act, ref sub, ref set, out value) == 0;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
            finally { if (pGuid != IntPtr.Zero) LocalFree(pGuid); }
        }

        private static bool SchemeExists(Guid g) { uint sz = 0; uint r = PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, ref sz); return (r == 0 || r == 234) && sz > 0; }
        private static bool TryGetOverlay(out Guid o) { o = Guid.Empty; try { return PowerGetActualOverlayScheme(out o) == 0; } catch (Exception ex) { Debug.WriteLine(ex.Message); return false; } }
        private static bool TrySetOverlay(Guid o) { try { return PowerSetActiveOverlayScheme(ref o) == 0; } catch (Exception ex) { Debug.WriteLine(ex.Message); return false; } }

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
                    _powerRequestHandle = h; return true;
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
            }
        }

        public void ReleaseExecutionPowerRequest()
        {
            IntPtr h; lock (_powerLock) { h = _powerRequestHandle; _powerRequestHandle = IntPtr.Zero; }
            if (h == IntPtr.Zero) return;
            try { PowerClearRequest(h, PowerRequestExecutionRequired); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
            finally { CloseHandle(h); }
        }

        public void Dispose() { ReleaseExecutionPowerRequest(); }

        public bool SetHighPerformanceScheme()
        {
            lock (_powerLock)
            {
                try
                {
                    Guid cur = GetActiveSchemeGuid();
                    if (_originalSchemeGuid == Guid.Empty) _originalSchemeGuid = cur;
                    bool switched = false; Guid target = HighPerformanceGuid;
                    if (cur == target) switched = true;
                    else if (SchemeExists(target) && PowerSetActiveScheme(IntPtr.Zero, ref target) == 0) { ClearSchemeCache(); switched = true; }
                    else
                    {
                        Guid curOv;
                        if (TryGetOverlay(out curOv) && curOv == BestPerformanceOverlayGuid) switched = true;
                        else { if (!_overlayChanged) _originalOverlayGuid = curOv; if (TrySetOverlay(BestPerformanceOverlayGuid)) { _overlayChanged = true; ClearSchemeCache(); switched = true; } }
                    }
                    AcquireExecutionPowerRequest();
                    DisableAcUsbSelectiveSuspend();
                    if (_isThermalGuardActive) { string d; EnableLaptopThermalGuard(out d); } else ApplySettingsWithFallback(GamingSet);
                    return switched;
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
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
                        TrySetOverlay((_originalOverlayGuid != Guid.Empty && _originalOverlayGuid != BestPerformanceOverlayGuid) ? _originalOverlayGuid : BalancedOverlayGuid);
                        _overlayChanged = false; _originalOverlayGuid = Guid.Empty; ClearSchemeCache();
                    }
                    if (_originalSchemeGuid != Guid.Empty)
                    {
                        Guid target = _originalSchemeGuid, cur = GetActiveSchemeGuid();
                        _originalSchemeGuid = Guid.Empty;
                        if (cur != target && SchemeExists(target))
                        {
                            if (PowerSetActiveScheme(IntPtr.Zero, ref target) != 0) RunPowerProcess("powercfg", "/setactive " + target);
                            ClearSchemeCache();
                        }
                    }
                    if (_isThermalGuardActive) { string d; EnableLaptopThermalGuard(out d); } else ApplySettingsWithFallback(StandardSet);
                    return true;
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
            }
        }

        private bool SetProcessorSettingsBatched(ProcSet[] settings)
        {
            if (settings == null || settings.Length == 0) return true;
            try
            {
                Guid active = GetActiveSchemeGuid(), sub = SubProcessorGuid;
                if (active == Guid.Empty) return false;
                bool allOk = true, anyChanged = false;
                for (int i = 0; i < settings.Length; i++)
                {
                    Guid g = settings[i].G; uint curAc, curDc;
                    bool acOk = PowerReadACValueIndex(IntPtr.Zero, ref active, ref sub, ref g, out curAc) == 0 && curAc == settings[i].Ac;
                    bool dcOk = PowerReadDCValueIndex(IntPtr.Zero, ref active, ref sub, ref g, out curDc) == 0 && curDc == settings[i].Dc;
                    if (acOk && dcOk) continue;
                    uint r1 = acOk ? 0u : PowerWriteACValueIndex(IntPtr.Zero, ref active, ref sub, ref g, settings[i].Ac);
                    uint r2 = dcOk ? 0u : PowerWriteDCValueIndex(IntPtr.Zero, ref active, ref sub, ref g, settings[i].Dc);
                    if (r1 == 0 || r2 == 0) anyChanged = true;
                    if (r1 != 0 || r2 != 0) allOk = false;
                }
                if (anyChanged) PowerSetActiveScheme(IntPtr.Zero, ref active);
                return allOk;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
        }

        private void ApplySettingsWithFallback(ProcSet[] settings)
        {
            if (SetProcessorSettingsBatched(settings)) return;
            var sb = new StringBuilder();
            for (int i = 0; i < settings.Length; i++)
                sb.AppendFormat("/setacvalueindex SCHEME_CURRENT 54533251-82be-4824-96c1-47b60b740d00 {0} {1} & powercfg /setdcvalueindex SCHEME_CURRENT 54533251-82be-4824-96c1-47b60b740d00 {0} {2} & ", settings[i].G, settings[i].Ac, settings[i].Dc);
            RunPowerProcess("cmd.exe", "/c powercfg " + sb + "powercfg /setactive SCHEME_CURRENT");
        }

        private void DisableAcUsbSelectiveSuspend()
        {
            try
            {
                Guid act = GetActiveSchemeGuid(), sub = SubUsbGuid, set = UsbSelectiveSuspendGuid;
                if (act == Guid.Empty) return;
                uint curAc;
                if (PowerReadACValueIndex(IntPtr.Zero, ref act, ref sub, ref set, out curAc) == 0 && curAc == 0) return;
                if (PowerWriteACValueIndex(IntPtr.Zero, ref act, ref sub, ref set, 0) == 0) PowerSetActiveScheme(IntPtr.Zero, ref act);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private bool TryApply(ProcSet[] s, string okMsg, string errPfx, out string message) { try { ApplySettingsWithFallback(s); message = okMsg; return true; } catch (Exception ex) { message = errPfx + ex.Message; return false; } }
        public bool UnparkCpuCores(out string message) { return TryApply(UnparkSet, "CPU Core Parking Disabled (100% active state).", "Failed to unpark CPU cores: ", out message); }
        public bool RestoreCpuCoreParking(out string message) { return TryApply(RestoreParkSet, "CPU Core Parking restored to Windows defaults.", "Failed to restore Core Parking: ", out message); }
        public bool IsInstantCooldownActive() { return _isInstantCooldownActive; }

        public bool IsLaptopThermalGuardActive()
        {
            uint boost, throttle;
            if (TryReadActiveAcSetting(PerfBoostModeGuid, out boost) && TryReadActiveAcSetting(ProcThrottleMaxGuid, out throttle))
                _isThermalGuardActive = boost == 0;
            return _isThermalGuardActive;
        }

        public bool EnableLaptopThermalGuard(out string message) { bool ok = TryApply(ThermalSet, "Laptop Thermal Guard active: Active ACPI fan curve & 99% CPU thermal ceiling applied.", "Thermal Guard error: ", out message); if (ok) _isThermalGuardActive = true; return ok; }
        public bool RestoreLaptopThermalGuard(out string message) { bool ok = TryApply(RestoreThermalSet, "Laptop Thermal Guard restored: 100% processor ceiling & Turbo Boost re-enabled.", "Thermal restore error: ", out message); if (ok) { _isThermalGuardActive = false; _isInstantCooldownActive = false; } return ok; }
        public bool EngageInstantCooldown(out string message) { bool ok = TryApply(CooldownSet, "Instant Cooldown active: ACPI fans engaged, Turbo off, CPU capped at 80%.", "Cooldown error: ", out message); if (ok) { _isInstantCooldownActive = true; _isThermalGuardActive = true; } return ok; }

        private static void RunPowerProcess(string file, string args)
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                try { using (var p = Process.Start(new ProcessStartInfo(file, args) { CreateNoWindow = true, UseShellExecute = false })) if (p != null) p.WaitForExit(1500); }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
            });
        }
    }
}
