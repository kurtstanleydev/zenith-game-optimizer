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

        private static readonly string[] ManagedEngineIniLines = new string[]
        {
            BlockStartMarker,
            "r.CreateShadersOnLoad=1",
            "r.Shaders.Optimize=1",
            "r.ShaderPipelineCache.Enabled=1",
            "r.ShaderPipelineCache.BatchSize=50",
            "r.ShaderPipelineCache.BackgroundBatchSize=16",
            "r.Streaming.LimitPoolSizeToVRAM=1",
            "r.Streaming.FramesForFullUpdate=2",
            "r.GTSyncType=1",
            "r.FinishCurrentFrame=0",
            "r.DontLimitOnBattery=1",
            "s.AsyncLoadingThreadEnabled=1",
            "s.EventDrivenLoaderEnabled=1",
            BlockEndMarker
        };

        public string GameId { get { return "wuwa"; } }
        public string GameName { get { return "Wuthering Waves"; } }

        public bool Apply(out string message) { return ApplyWuWaZeroDrawbackSuite(out message); }
        public bool Restore(out string message) { return RestoreWuWaZeroDrawbackSuite(out message); }

        public string GetStatus()
        {
            string exePath = ResolveWuWaClientExePath();
            bool iniActive = IsWuWaEngineIniTuned();
            bool gpuActive = IsWuWaGpuPreferenceActive();
            bool fsoActive = IsWuWaFullscreenOptDisabled();

            if (string.IsNullOrEmpty(exePath) && !iniActive && !gpuActive && !fsoActive)
                return "Not Installed (ACE-Safe Standby)";
            if (iniActive && gpuActive && fsoActive)
                return "Optimized (UE4 Anti-Stutter + High-Perf GPU + DirectFlip)";

            var active = new List<string>(3);
            if (iniActive) active.Add("UE4 Engine.ini");
            if (gpuActive) active.Add("High-Perf GPU");
            if (fsoActive) active.Add("DirectFlip FSO");
            return active.Count > 0 ? ("Active: " + string.Join(", ", active.ToArray())) : "Standard (ACE-Safe Ready)";
        }

        public string FindWuWaClientExe()
        {
            try { return StandaloneGameDetector.FindWutheringWavesClientExe(); }
            catch (Exception ex)
            {
                Debug.WriteLine("[WutheringWavesTuner] FindWuWaClientExe: " + ex.Message);
                return null;
            }
        }

        public string FindWuWaConfigDir()
        {
            try
            {
                string dir = FindWuWaClientExe();
                for (int i = 0; i < 3 && !string.IsNullOrEmpty(dir); i++)
                    dir = Path.GetDirectoryName(dir);
                if (string.IsNullOrEmpty(dir)) return null;
                string configDir = Path.Combine(dir, @"Saved\Config\WindowsNoEditor");
                return (Directory.Exists(configDir) || Directory.Exists(dir)) ? configDir : null;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[WutheringWavesTuner] FindWuWaConfigDir: " + ex.Message);
                return null;
            }
        }

        public bool ApplyEngineIniTuningToDir(string configDir, out string message)
        {
            if (string.IsNullOrWhiteSpace(configDir))
            {
                message = "Wuthering Waves config directory not specified.";
                return false;
            }
            try
            {
                if (!Directory.Exists(configDir)) Directory.CreateDirectory(configDir);
                string iniPath = Path.Combine(configDir, EngineIniFileName);
                string original = File.Exists(iniPath) ? File.ReadAllText(iniPath) : string.Empty;
                if (File.Exists(iniPath)) TunerHelper.BackupConfig(iniPath);

                string updated = BuildTunedEngineIniContent(original);
                if (!File.Exists(iniPath) || !string.Equals(original, updated, StringComparison.Ordinal))
                    TunerHelper.WriteFileAtomic(iniPath, updated);

                message = "Wuthering Waves UE4 anti-stutter shader & streaming CVars applied to Engine.ini (ACE-safe, user settings preserved).";
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[WutheringWavesTuner] ApplyEngineIniTuningToDir: " + ex.Message);
                message = "Failed to apply Wuthering Waves Engine.ini tuning: " + ex.Message;
                return false;
            }
        }

        public bool RestoreEngineIniTuningInDir(string configDir, out string message)
        {
            if (string.IsNullOrWhiteSpace(configDir))
            {
                message = "Wuthering Waves config directory not specified.";
                return false;
            }
            try
            {
                string iniPath = Path.Combine(configDir, EngineIniFileName);
                if (!File.Exists(iniPath))
                {
                    message = "Wuthering Waves Engine.ini not found; no changes to restore.";
                    return true;
                }

                bool removed;
                string restored = StripManagedBlock(File.ReadAllText(iniPath), out removed);
                if (!removed)
                {
                    message = "Wuthering Waves Engine.ini already has no Zenith tuning block.";
                    return true;
                }

                TunerHelper.WriteFileAtomic(iniPath, restored);
                message = "Wuthering Waves Engine.ini restored (Zenith UE4 block removed; user sections preserved).";
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[WutheringWavesTuner] RestoreEngineIniTuningInDir: " + ex.Message);
                message = "Failed to restore Wuthering Waves Engine.ini: " + ex.Message;
                return false;
            }
        }

        public bool IsEngineIniTunedInDir(string configDir)
        {
            if (string.IsNullOrWhiteSpace(configDir)) return false;
            try
            {
                string iniPath = Path.Combine(configDir, EngineIniFileName);
                if (!File.Exists(iniPath)) return false;
                string content = File.ReadAllText(iniPath);
                int startIdx = content.IndexOf(BlockStartMarker, StringComparison.Ordinal);
                if (startIdx < 0) return false;
                return content.IndexOf(BlockEndMarker, startIdx + BlockStartMarker.Length, StringComparison.Ordinal) > startIdx;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[WutheringWavesTuner] IsEngineIniTunedInDir: " + ex.Message);
                return false;
            }
        }

        public bool ApplyWuWaEngineIniTuning(out string message) { return ApplyEngineIniTuningToDir(FindWuWaConfigDir(), out message); }
        public bool RestoreWuWaEngineIniTuning(out string message) { return RestoreEngineIniTuningInDir(FindWuWaConfigDir(), out message); }
        public bool IsWuWaEngineIniTuned() { return IsEngineIniTunedInDir(FindWuWaConfigDir()); }

        public bool EnforceDiscreteGpuForWuWa(out string message)
        {
            string exePath = ResolveWuWaClientExePath();
            if (string.IsNullOrEmpty(exePath))
            {
                message = "Skipped DirectX GPU preference for Wuthering Waves: installation not found.";
                return true;
            }
            return TunerHelper.SetWindowsGpuPreference(exePath, 2, out message);
        }

        public bool DisableWuWaFullscreenOptimizations(out string message)
        {
            string exePath = ResolveWuWaClientExePath();
            if (string.IsNullOrEmpty(exePath))
            {
                message = "Skipped Fullscreen Optimizations override for Wuthering Waves: installation not found.";
                return true;
            }
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AppCompatLayersSubKey))
                {
                    if (key != null) key.SetValue(exePath, AppCompatFsoValue, RegistryValueKind.String);
                }
                message = "Fullscreen Optimizations disabled and High-DPI scaling enforced for " + ClientExeName + ".";
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[WutheringWavesTuner] DisableWuWaFullscreenOptimizations: " + ex.Message);
                message = "Failed to disable Fullscreen Optimizations for Wuthering Waves: " + ex.Message;
                return false;
            }
        }

        public bool IsWuWaGpuPreferenceActive() { return HasRegistryToken(GpuPrefsSubKey, ResolveWuWaClientExePath(), "GpuPreference=2"); }
        public bool IsWuWaFullscreenOptDisabled() { return HasRegistryToken(AppCompatLayersSubKey, ResolveWuWaClientExePath(), "DISABLEDXMAXIMIZEDWINDOWEDMODE"); }
        public bool IsWuWaZeroDrawbackSuiteActive() { return IsWuWaEngineIniTuned() && IsWuWaGpuPreferenceActive() && IsWuWaFullscreenOptDisabled(); }

        public bool ApplyWuWaZeroDrawbackSuite(out string message)
        {
            string exePath = ResolveWuWaClientExePath();
            string configDir = FindWuWaConfigDir();
            if (string.IsNullOrEmpty(exePath) && string.IsNullOrEmpty(configDir))
            {
                message = "Wuthering Waves installation not detected. Install or launch the game to apply tuning.";
                return false;
            }

            string gpuMsg, fsoMsg;
            string iniMsg = "Config folder not found yet.";
            bool gpuOk = EnforceDiscreteGpuForWuWa(out gpuMsg);
            bool fsoOk = DisableWuWaFullscreenOptimizations(out fsoMsg);
            bool iniOk = string.IsNullOrEmpty(configDir) || ApplyEngineIniTuningToDir(configDir, out iniMsg);

            if (gpuOk && fsoOk && iniOk)
            {
                message = "Wuthering Waves Zero-Drawback Suite active: High-Performance GPU, Fullscreen Optimizations disabled, and ACE-safe UE4 Engine.ini tuning applied.";
                return true;
            }
            message = string.Format("Wuthering Waves suite partially applied (GPU: {0} | FSO: {1} | Engine.ini: {2}).", gpuMsg, fsoMsg, iniMsg);
            return false;
        }

        public bool RestoreWuWaZeroDrawbackSuite(out string message)
        {
            try
            {
                string configDir = FindWuWaConfigDir();
                string iniMsg = "No Engine.ini changes.";
                bool iniOk = string.IsNullOrEmpty(configDir) || RestoreEngineIniTuningInDir(configDir, out iniMsg);

                string exePath = ResolveWuWaClientExePath();
                if (!string.IsNullOrEmpty(exePath))
                {
                    DeleteExactRegistryValue(GpuPrefsSubKey, exePath);
                    DeleteExactRegistryValue(AppCompatLayersSubKey, exePath);
                }
                else
                {
                    TunerHelper.DeleteRegistryValuesByExe(GpuPrefsSubKey, ClientExeName);
                    TunerHelper.DeleteRegistryValuesByExe(AppCompatLayersSubKey, ClientExeName);
                }

                message = iniOk
                    ? "Wuthering Waves Zero-Drawback Suite restored: Engine.ini block removed and GPU/Fullscreen overrides cleared."
                    : "Wuthering Waves overrides cleared, but Engine.ini restore reported: " + iniMsg;
                return iniOk;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[WutheringWavesTuner] RestoreWuWaZeroDrawbackSuite: " + ex.Message);
                message = "Failed to restore Wuthering Waves settings: " + ex.Message;
                return false;
            }
        }

        private string ResolveWuWaClientExePath()
        {
            string exePath = FindWuWaClientExe();
            return !string.IsNullOrEmpty(exePath) ? exePath : TunerHelper.ResolveExecutableFullPath(ClientExeName);
        }

        private static string BuildTunedEngineIniContent(string original)
        {
            bool hadExistingBlock;
            string cleaned = StripManagedBlock(original, out hadExistingBlock);
            string newline = DetectNewline(original);
            List<string> lines = SplitLines(cleaned);

            int sysIdx = lines.FindIndex(l => string.Equals(l.Trim(), SystemSettingsHeader, StringComparison.OrdinalIgnoreCase));
            if (sysIdx >= 0)
            {
                int nextSecIdx = lines.FindIndex(sysIdx + 1, IsIniSectionHeader);
                int insertIdx = (nextSecIdx >= 0 ? nextSecIdx : lines.Count) - 1;
                while (insertIdx > sysIdx && string.IsNullOrWhiteSpace(lines[insertIdx])) insertIdx--;
                lines.InsertRange(insertIdx + 1, ManagedEngineIniLines);
            }
            else
            {
                if (lines.Count > 0 && !string.IsNullOrWhiteSpace(lines[lines.Count - 1])) lines.Add(string.Empty);
                lines.Add(SystemSettingsHeader);
                lines.AddRange(ManagedEngineIniLines);
            }
            return lines.Count == 0 ? string.Empty : (string.Join(newline, lines.ToArray()) + newline);
        }

        private static string StripManagedBlock(string content, out bool removed)
        {
            removed = false;
            if (string.IsNullOrEmpty(content)) return string.Empty;

            string newline = DetectNewline(content);
            List<string> lines = SplitLines(content);
            while (true)
            {
                int startIdx = lines.FindIndex(l => string.Equals(l.Trim(), BlockStartMarker, StringComparison.Ordinal));
                if (startIdx < 0) break;
                int endIdx = lines.FindIndex(startIdx + 1, l => string.Equals(l.Trim(), BlockEndMarker, StringComparison.Ordinal));
                if (endIdx < 0) break;
                lines.RemoveRange(startIdx, endIdx - startIdx + 1);
                removed = true;
            }

            if (!removed) return content;
            while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[lines.Count - 1])) lines.RemoveAt(lines.Count - 1);
            return lines.Count == 0 ? string.Empty : (string.Join(newline, lines.ToArray()) + newline);
        }

        private static bool IsIniSectionHeader(string line)
        {
            string trimmed = line != null ? line.Trim() : string.Empty;
            return trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']';
        }

        private static string DetectNewline(string text)
        {
            return (!string.IsNullOrEmpty(text) && text.IndexOf("\r\n", StringComparison.Ordinal) < 0 && text.IndexOf('\n') >= 0) ? "\n" : "\r\n";
        }

        private static List<string> SplitLines(string text)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text)) return lines;
            string[] parts = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            int count = (parts.Length > 0 && parts[parts.Length - 1].Length == 0) ? (parts.Length - 1) : parts.Length;
            for (int i = 0; i < count; i++) lines.Add(parts[i]);
            return lines;
        }

        private static bool HasRegistryToken(string subKey, string exePath, string token)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(subKey))
                {
                    if (key == null) return false;
                    if (!string.IsNullOrEmpty(exePath))
                    {
                        object val = key.GetValue(exePath);
                        return val != null && val.ToString().IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                    foreach (string name in key.GetValueNames())
                    {
                        if (!name.EndsWith(ClientExeName, StringComparison.OrdinalIgnoreCase)) continue;
                        object val = key.GetValue(name);
                        if (val != null && val.ToString().IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine("[WutheringWavesTuner] HasRegistryToken: " + ex.Message); }
            return false;
        }

        private static void DeleteExactRegistryValue(string subKey, string valueName)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(subKey, true))
                {
                    if (key != null) key.DeleteValue(valueName, false);
                }
            }
            catch (Exception ex) { Debug.WriteLine("[WutheringWavesTuner] DeleteExactRegistryValue: " + ex.Message); }
        }
    }
}
