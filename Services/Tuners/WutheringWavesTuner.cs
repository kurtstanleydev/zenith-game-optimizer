using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using ZenithOptimizer.Services.Launcher;

namespace ZenithOptimizer.Services.Tuners
{
    public class WutheringWavesTuner : IGameTuner
    {
        private const string ClientExeName = "Client-Win64-Shipping.exe";
        private const string EngineIniFileName = "Engine.ini";
        private const string SystemSettingsHeader = "[SystemSettings]";
        private const string BlockStartMarker = "; === ZENITH_WUWA_START ===";
        private const string BlockEndMarker = "; === ZENITH_WUWA_END ===";
        private const string GpuPrefsSubKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
        private const string AppCompatLayersSubKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
        private const string AppCompatFsoValue = "~ DISABLEDXMAXIMIZEDWINDOWEDMODE HIGHDPIAWARE";

        private static readonly string[] ManagedEngineIniLines =
        {
            BlockStartMarker, "r.CreateShadersOnLoad=1", "r.Shaders.Optimize=1", "r.ShaderPipelineCache.Enabled=1",
            "r.ShaderPipelineCache.BatchSize=50", "r.ShaderPipelineCache.BackgroundBatchSize=16", "r.Streaming.LimitPoolSizeToVRAM=1",
            "r.Streaming.FramesForFullUpdate=2", "r.GTSyncType=1", "r.FinishCurrentFrame=0", "r.DontLimitOnBattery=1",
            "s.AsyncLoadingThreadEnabled=1", "s.EventDrivenLoaderEnabled=1", BlockEndMarker
        };

        public string GameId { get { return "wuwa"; } }
        public string GameName { get { return "Wuthering Waves"; } }
        public bool Apply(out string message) { return ApplyWuWaZeroDrawbackSuite(out message); }
        public bool Restore(out string message) { return RestoreWuWaZeroDrawbackSuite(out message); }

        public string GetStatus()
        {
            string exe = ResolveWuWaClientExePath();
            bool ini = IsWuWaEngineIniTuned(), gpu = IsWuWaGpuPreferenceActive(), fso = IsWuWaFullscreenOptDisabled();
            if (string.IsNullOrEmpty(exe) && !ini && !gpu && !fso) return "Not Installed (ACE-Safe Standby)";
            if (ini && gpu && fso) return "Optimized (UE4 Anti-Stutter + High-Perf GPU + DirectFlip)";
            var active = new List<string>(3);
            if (ini) active.Add("UE4 Engine.ini"); if (gpu) active.Add("High-Perf GPU"); if (fso) active.Add("DirectFlip FSO");
            return active.Count > 0 ? ("Active: " + string.Join(", ", active.ToArray())) : "Standard (ACE-Safe Ready)";
        }

        public string FindWuWaClientExe()
        {
            try { return StandaloneGameDetector.FindWutheringWavesClientExe(); }
            catch (Exception ex) { Debug.WriteLine("[WuWa] FindExe: " + ex.Message); return null; }
        }

        public string FindWuWaConfigDir()
        {
            try
            {
                string dir = FindWuWaClientExe();
                for (int i = 0; i < 3 && !string.IsNullOrEmpty(dir); i++) dir = Path.GetDirectoryName(dir);
                if (string.IsNullOrEmpty(dir)) return null;
                string cfg = Path.Combine(dir, @"Saved\Config\WindowsNoEditor");
                return (Directory.Exists(cfg) || Directory.Exists(dir)) ? cfg : null;
            }
            catch (Exception ex) { Debug.WriteLine("[WuWa] FindCfg: " + ex.Message); return null; }
        }

        public bool ApplyEngineIniTuningToDir(string configDir, out string message)
        {
            if (string.IsNullOrWhiteSpace(configDir)) { message = "Wuthering Waves config directory not specified."; return false; }
            try
            {
                if (!Directory.Exists(configDir)) Directory.CreateDirectory(configDir);
                string iniPath = Path.Combine(configDir, EngineIniFileName);
                string orig = File.Exists(iniPath) ? File.ReadAllText(iniPath) : string.Empty;
                if (File.Exists(iniPath)) TunerHelper.BackupConfig(iniPath);
                string updated = BuildTunedEngineIniContent(orig);
                if (!File.Exists(iniPath) || !string.Equals(orig, updated, StringComparison.Ordinal)) TunerHelper.WriteFileAtomic(iniPath, updated);
                message = "Wuthering Waves UE4 anti-stutter shader & streaming CVars applied to Engine.ini (ACE-safe).";
                return true;
            }
            catch (Exception ex) { message = "Failed to apply WuWa Engine.ini tuning: " + ex.Message; return false; }
        }

        public bool RestoreEngineIniTuningInDir(string configDir, out string message)
        {
            if (string.IsNullOrWhiteSpace(configDir)) { message = "Wuthering Waves config directory not specified."; return false; }
            try
            {
                string iniPath = Path.Combine(configDir, EngineIniFileName);
                if (!File.Exists(iniPath)) { message = "Wuthering Waves Engine.ini not found; no changes to restore."; return true; }
                bool removed;
                string restored = StripManagedBlock(File.ReadAllText(iniPath), out removed);
                if (!removed) { message = "Wuthering Waves Engine.ini already has no Zenith tuning block."; return true; }
                TunerHelper.WriteFileAtomic(iniPath, restored);
                message = "Wuthering Waves Engine.ini restored (Zenith UE4 block removed; user sections preserved).";
                return true;
            }
            catch (Exception ex) { message = "Failed to restore WuWa Engine.ini: " + ex.Message; return false; }
        }

        public bool IsEngineIniTunedInDir(string configDir)
        {
            if (string.IsNullOrWhiteSpace(configDir)) return false;
            try
            {
                string p = Path.Combine(configDir, EngineIniFileName);
                if (!File.Exists(p)) return false;
                string c = File.ReadAllText(p);
                int s = c.IndexOf(BlockStartMarker, StringComparison.Ordinal);
                return s >= 0 && c.IndexOf(BlockEndMarker, s + BlockStartMarker.Length, StringComparison.Ordinal) > s;
            }
            catch (Exception ex) { Debug.WriteLine("[WuWa] IsTuned: " + ex.Message); return false; }
        }

        public bool ApplyWuWaEngineIniTuning(out string message) { return ApplyEngineIniTuningToDir(FindWuWaConfigDir(), out message); }
        public bool RestoreWuWaEngineIniTuning(out string message) { return RestoreEngineIniTuningInDir(FindWuWaConfigDir(), out message); }
        public bool IsWuWaEngineIniTuned() { return IsEngineIniTunedInDir(FindWuWaConfigDir()); }

        public bool EnforceDiscreteGpuForWuWa(out string message)
        {
            string exe = ResolveWuWaClientExePath();
            if (string.IsNullOrEmpty(exe)) { message = "Skipped DirectX GPU preference for Wuthering Waves: installation not found."; return true; }
            return TunerHelper.SetWindowsGpuPreference(exe, 2, out message);
        }

        public bool DisableWuWaFullscreenOptimizations(out string message)
        {
            string exe = ResolveWuWaClientExePath();
            if (string.IsNullOrEmpty(exe)) { message = "Skipped Fullscreen Optimizations override for Wuthering Waves: installation not found."; return true; }
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AppCompatLayersSubKey))
                    if (key != null) key.SetValue(exe, AppCompatFsoValue, RegistryValueKind.String);
                message = "Fullscreen Optimizations disabled and High-DPI scaling enforced for " + ClientExeName + ".";
                return true;
            }
            catch (Exception ex) { message = "Failed to disable FSO for WuWa: " + ex.Message; return false; }
        }

        public bool IsWuWaGpuPreferenceActive() { return TunerHelper.IsGpuPreferenceActive(ClientExeName); }
        public bool IsWuWaFullscreenOptDisabled() { return TunerHelper.IsFsoBypassActive(ClientExeName); }
        public bool IsWuWaZeroDrawbackSuiteActive() { return IsWuWaEngineIniTuned() && IsWuWaGpuPreferenceActive() && IsWuWaFullscreenOptDisabled(); }

        public bool ApplyWuWaZeroDrawbackSuite(out string message)
        {
            string exe = ResolveWuWaClientExePath(), cfg = FindWuWaConfigDir();
            if (string.IsNullOrEmpty(exe) && string.IsNullOrEmpty(cfg)) { message = "Wuthering Waves installation not detected."; return false; }
            string gm, fm, im = "Config folder not found yet.";
            bool g = EnforceDiscreteGpuForWuWa(out gm), f = DisableWuWaFullscreenOptimizations(out fm), i = string.IsNullOrEmpty(cfg) || ApplyEngineIniTuningToDir(cfg, out im);
            message = (g && f && i)
                ? "Wuthering Waves Zero-Drawback Suite active: High-Perf GPU, FSO disabled, and ACE-safe UE4 Engine.ini applied."
                : string.Format("WuWa suite partially applied (GPU: {0} | FSO: {1} | Engine.ini: {2}).", gm, fm, im);
            return g && f && i;
        }

        public bool RestoreWuWaZeroDrawbackSuite(out string message)
        {
            try
            {
                string cfg = FindWuWaConfigDir(), iniMsg = "No Engine.ini changes.";
                bool iniOk = string.IsNullOrEmpty(cfg) || RestoreEngineIniTuningInDir(cfg, out iniMsg);
                TunerHelper.DeleteRegistryValuesByExe(GpuPrefsSubKey, ClientExeName);
                TunerHelper.DeleteRegistryValuesByExe(AppCompatLayersSubKey, ClientExeName);
                message = iniOk ? "Wuthering Waves Zero-Drawback Suite restored." : "WuWa overrides cleared; Engine.ini: " + iniMsg;
                return iniOk;
            }
            catch (Exception ex) { message = "Failed to restore WuWa settings: " + ex.Message; return false; }
        }

        private string ResolveWuWaClientExePath() { return FindWuWaClientExe() ?? TunerHelper.ResolveExecutableFullPath(ClientExeName); }

        private static string BuildTunedEngineIniContent(string original)
        {
            bool had; string cleaned = StripManagedBlock(original, out had), nl = DetectNewline(original);
            var lines = SplitLines(cleaned);
            int sysIdx = lines.FindIndex(l => string.Equals(l.Trim(), SystemSettingsHeader, StringComparison.OrdinalIgnoreCase));
            if (sysIdx >= 0)
            {
                int next = lines.FindIndex(sysIdx + 1, l => { string t = (l ?? "").Trim(); return t.Length >= 2 && t[0] == '[' && t[t.Length - 1] == ']'; });
                int ins = (next >= 0 ? next : lines.Count) - 1;
                while (ins > sysIdx && string.IsNullOrWhiteSpace(lines[ins])) ins--;
                lines.InsertRange(ins + 1, ManagedEngineIniLines);
            }
            else
            {
                if (lines.Count > 0 && !string.IsNullOrWhiteSpace(lines[lines.Count - 1])) lines.Add(string.Empty);
                lines.Add(SystemSettingsHeader); lines.AddRange(ManagedEngineIniLines);
            }
            return lines.Count == 0 ? string.Empty : (string.Join(nl, lines.ToArray()) + nl);
        }

        private static string StripManagedBlock(string content, out bool removed)
        {
            removed = false;
            if (string.IsNullOrEmpty(content)) return string.Empty;
            string nl = DetectNewline(content);
            var lines = SplitLines(content);
            while (true)
            {
                int s = lines.FindIndex(l => string.Equals(l.Trim(), BlockStartMarker, StringComparison.Ordinal));
                if (s < 0) break;
                int e = lines.FindIndex(s + 1, l => string.Equals(l.Trim(), BlockEndMarker, StringComparison.Ordinal));
                if (e < 0) break;
                lines.RemoveRange(s, e - s + 1); removed = true;
            }
            if (!removed) return content;
            while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[lines.Count - 1])) lines.RemoveAt(lines.Count - 1);
            return lines.Count == 0 ? string.Empty : (string.Join(nl, lines.ToArray()) + nl);
        }

        private static string DetectNewline(string t) { return (!string.IsNullOrEmpty(t) && t.IndexOf("\r\n", StringComparison.Ordinal) < 0 && t.IndexOf('\n') >= 0) ? "\n" : "\r\n"; }

        private static List<string> SplitLines(string text)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text)) return lines;
            string[] parts = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            int count = (parts.Length > 0 && parts[parts.Length - 1].Length == 0) ? (parts.Length - 1) : parts.Length;
            for (int i = 0; i < count; i++) lines.Add(parts[i]);
            return lines;
        }
    }
}
