using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using ZenithOptimizer.Services.Launcher;

namespace ZenithOptimizer.Services.Tuners
{
    public static class TunerHelper
    {
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const int RelationProcessorCore = 0;

        private static readonly object _topologyLock = new object();
        private static bool _topologyInitialized;
        private static long _cachedGameMask;
        private static long _cachedEmulatorMask;
        private static long _cachedAudioCoreMask;

        private static readonly object _exeCacheLock = new object();
        private static readonly Dictionary<string, string> _exePathCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Regex NextSectionRegex = new Regex(@"(?m)^\[[^\]]+\]", RegexOptions.Compiled);
        private static readonly ConcurrentDictionary<string, Regex> _regexCache = new ConcurrentDictionary<string, Regex>(StringComparer.Ordinal);

        private static Regex GetCachedRegex(string pattern, RegexOptions options)
        {
            string ck = ((int)options).ToString(CultureInfo.InvariantCulture) + ":" + pattern;
            Regex rx;
            if (_regexCache.TryGetValue(ck, out rx)) return rx;
            if (_regexCache.Count >= 256) _regexCache.Clear();
            return (_regexCache[ck] = new Regex(pattern, options));
        }

        [DllImport("dnsapi.dll", EntryPoint = "DnsFlushResolverCache")] private static extern int DnsFlushResolverCache();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr hObject);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetLogicalProcessorInformationEx(int relationshipType, IntPtr buffer, ref int returnedLength);

        public static bool IsProcessRunning(string processBaseName)
        {
            if (string.IsNullOrWhiteSpace(processBaseName)) return false;
            try
            {
                Process[] procs = Process.GetProcessesByName(processBaseName);
                bool running = procs != null && procs.Length > 0;
                if (procs != null) foreach (Process p in procs) { try { p.Dispose(); } catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); } }
                return running;
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); return false; }
        }

        public static void WriteFileAtomic(string path, string content)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException("path");
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tempPath = path + ".tmp";
            try
            {
                File.WriteAllText(tempPath, content);
                if (!File.Exists(path)) { File.Move(tempPath, path); return; }
                try { File.Replace(tempPath, path, null); }
                catch (Exception exRep)
                {
                    Debug.WriteLine("[TunerHelper] File.Replace fallback: " + exRep.Message);
                    File.Copy(tempPath, path, true);
                    File.Delete(tempPath);
                }
            }
            finally
            {
                if (File.Exists(tempPath) && File.Exists(path))
                    try { File.Delete(tempPath); } catch (Exception exDel) { Debug.WriteLine(exDel.Message); }
            }
        }

        public static void BackupConfig(string path)
        {
            try { if (string.IsNullOrEmpty(path) || !File.Exists(path)) return; string bak = path + ".zenith.bak"; if (!File.Exists(bak)) File.Copy(path, bak); }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
        }

        public static bool RestoreBackup(string path, string successMsg, out string message)
        {
            if (string.IsNullOrEmpty(path)) { message = "Configuration path not specified."; return false; }
            try
            {
                string bak = path + ".zenith.bak";
                if (!File.Exists(bak)) { message = "No previous configuration backup found."; return false; }
                WriteFileAtomic(path, File.ReadAllText(bak));
                message = successMsg; return true;
            }
            catch (Exception ex) { message = "Failed to restore backup: " + ex.Message; return false; }
        }

        public static string ReplaceOrInsert(string content, string section, string key, string value)
        {
            if (content == null) content = string.Empty;
            Match secMatch = content.IndexOf(section, StringComparison.OrdinalIgnoreCase) >= 0
                ? GetCachedRegex(@"(?m)^\[\s*" + Regex.Escape(section) + @"\s*\]", RegexOptions.IgnoreCase).Match(content) : Match.Empty;
            if (!secMatch.Success)
            {
                string prefix = string.IsNullOrEmpty(content) || content.EndsWith("\r\n") || content.EndsWith("\n") ? "" : "\r\n";
                return content + prefix + "[" + section + "]\r\n" + key + "=" + value + "\r\n";
            }
            int bodyStart = secMatch.Index + secMatch.Length;
            Match nextSec = NextSectionRegex.Match(content, bodyStart);
            int bodyLen = nextSec.Success ? (nextSec.Index - bodyStart) : (content.Length - bodyStart);
            string body = content.Substring(bodyStart, bodyLen);
            if (body.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Regex keyRx = GetCachedRegex(@"(?m)^([ \t]*" + Regex.Escape(key) + @"[ \t]*=[ \t]*)(?:""[^""\r\n]*""|'[^'\r\n]*'|[+-]?\d+(?:\.\d+)?|true|false|[^\r\n]*)", RegexOptions.IgnoreCase);
                bool matched = false;
                string updated = keyRx.Replace(body, delegate(Match m) { matched = true; return m.Groups[1].Value + value; });
                if (matched) return content.Substring(0, bodyStart) + updated + content.Substring(bodyStart + bodyLen);
            }
            return content.Substring(0, bodyStart) + "\r\n" + key + "=" + value + content.Substring(bodyStart);
        }

        private static bool TransformConfigFile(string path, Func<string, string> transform, string successMsg, out string message)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) { message = "Config file not found."; return false; }
            try
            {
                string orig = File.ReadAllText(path);
                string updated = transform(orig);
                if (!string.Equals(orig, updated, StringComparison.Ordinal)) { BackupConfig(path); WriteFileAtomic(path, updated); }
                message = successMsg;
                return true;
            }
            catch (Exception ex) { message = "Failed to update config: " + ex.Message; return false; }
        }

        public static bool UpdateIniSetting(string iniPath, string section, string key, string value, string successMsg, out string message) { return TransformConfigFile(iniPath, delegate(string t) { return ReplaceOrInsert(t, section, key, value); }, successMsg, out message); }
        public static bool UpdateRegexInFile(string filePath, string pattern, string replacement, string successMsg, out string message) { return TransformConfigFile(filePath, delegate(string t) { return GetCachedRegex(pattern, RegexOptions.None).Replace(t, replacement); }, successMsg, out message); }

        public static long CleanFolderFiles(string folder)
        {
            long freed = 0;
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return 0;
            try
            {
                foreach (string f in Directory.GetFiles(folder, "*.*", SearchOption.AllDirectories))
                {
                    try
                    {
                        FileInfo fi = new FileInfo(f);
                        long len = fi.Length;
                        fi.Delete();
                        freed += len;
                    }
                    catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                }
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
            return freed;
        }

        public static bool FlushSystemDns(out string message)
        {
            try { DnsFlushResolverCache(); message = "Windows DNS Resolver Cache flushed (eliminated stale server routing)."; return true; }
            catch (Exception ex) { message = "DNS Flush: " + ex.Message; return false; }
        }

        public static string ResolveExecutableFullPath(string executablePathOrName)
        {
            if (string.IsNullOrWhiteSpace(executablePathOrName)) return null;
            string cleaned = executablePathOrName.Trim().Trim('"');
            if (Path.IsPathRooted(cleaned)) return cleaned;
            lock (_exeCacheLock)
            {
                string cached;
                if (_exePathCache.TryGetValue(cleaned, out cached) && File.Exists(cached)) return cached;
            }
            string baseName = Path.GetFileNameWithoutExtension(cleaned);
            string resolved = null;
            try
            {
                foreach (Process p in Process.GetProcessesByName(baseName))
                {
                    IntPtr hProc = IntPtr.Zero;
                    try
                    {
                        if (resolved == null)
                        {
                            hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, p.Id);
                            StringBuilder sb = new StringBuilder(1024);
                            int sz = sb.Capacity;
                            if (hProc != IntPtr.Zero && QueryFullProcessImageName(hProc, 0, sb, ref sz) && sz > 0) resolved = sb.ToString();
                        }
                    }
                    catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                    finally { if (hProc != IntPtr.Zero) CloseHandle(hProc); p.Dispose(); }
                }
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
            if (string.IsNullOrEmpty(resolved)) resolved = ResolveKnownInstallPath(Path.GetFileName(cleaned));
            if (!string.IsNullOrEmpty(resolved) && File.Exists(resolved))
            {
                lock (_exeCacheLock) { _exePathCache[cleaned] = resolved; }
            }
            return resolved;
        }

        private static string ResolveKnownInstallPath(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            try
            {
                string[] dirs = new[] {
                    BlueStacksOptimizer.ResolveInstallDirectory(),
                    @"C:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64",
                    @"D:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64"
                };
                foreach (string d in dirs) { string p = Path.Combine(d, fileName); if (File.Exists(p)) return p; }
                string rbxDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\Versions");
                if (fileName.Equals("RobloxPlayerBeta.exe", StringComparison.OrdinalIgnoreCase) && Directory.Exists(rbxDir))
                {
                    foreach (string dir in Directory.GetDirectories(rbxDir))
                    {
                        string p = Path.Combine(dir, fileName);
                        if (File.Exists(p)) return p;
                    }
                }
                string[] steamRels = new[] {
                    @"steamapps\common\Counter-Strike Global Offensive\game\bin\win64\" + fileName,
                    @"steamapps\common\TEKKEN 8\Polaris\Binaries\Win64\" + fileName,
                    @"steamapps\common\TEKKEN 7\TekkenGame\Binaries\Win64\" + fileName
                };
                foreach (string lib in SteamGameDetector.GetSteamLibraryPaths())
                    foreach (string rel in steamRels) { string p = Path.Combine(lib, rel); if (File.Exists(p)) return p; }
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
            return null;
        }

        private static bool SetExeRegistrySetting(string subKey, string executablePathOrName, string regValue, string actionLabel, string successFmt, out string message)
        {
            try
            {
                string fullPath = ResolveExecutableFullPath(executablePathOrName);
                if (string.IsNullOrEmpty(fullPath))
                {
                    message = string.Format("Skipped {0} for {1}: full executable path not found.", actionLabel, executablePathOrName);
                    return true;
                }
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(subKey))
                {
                    if (key != null) key.SetValue(fullPath, regValue, RegistryValueKind.String);
                }
                message = string.Format(successFmt, Path.GetFileName(fullPath));
                return true;
            }
            catch (Exception ex) { message = "Failed to set " + actionLabel + ": " + ex.Message; return false; }
        }

        public static bool SetWindowsGpuPreference(string executablePathOrName, int preference, out string message)
        {
            string mode = preference == 2 ? "High Performance (Dedicated GPU)" : "Power Saving";
            return SetExeRegistrySetting(@"Software\Microsoft\DirectX\UserGpuPreferences", executablePathOrName,
                "GpuPreference=" + preference + ";", "DirectX GPU preference",
                "DirectX GPU preference set to " + mode + " for {0}.", out message);
        }

        public static bool SetWindowsFullscreenOptimizationBypass(string executablePathOrName, out string message)
        {
            return SetExeRegistrySetting(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", executablePathOrName,
                "~ HIGHDPIAWARE", "DirectFlip DPI flag",
                "DirectFlip presentation & high-DPI scaling enabled for {0} (Alt+Tab safe).", out message);
        }

        public static void DeleteRegistryValuesByExe(string subKeyPath, string exeFileName)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(subKeyPath, true))
                {
                    if (key == null) return;
                    foreach (string v in key.GetValueNames())
                        if (v.Equals(exeFileName, StringComparison.OrdinalIgnoreCase) || v.EndsWith("\\" + exeFileName, StringComparison.OrdinalIgnoreCase))
                            key.DeleteValue(v, false);
                }
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
        }

        private static int CountMaskBits(long mask)
        {
            ulong u = (ulong)mask; int bits = 0;
            while (u != 0) { u &= (u - 1); bits++; }
            return bits;
        }

        private static void EnsureTopologyCached()
        {
            if (_topologyInitialized) return;
            lock (_topologyLock)
            {
                if (_topologyInitialized) return;
                int total = Math.Min(Environment.ProcessorCount, 64), len = 0;
                long fullMask = (total >= 64) ? -1L : ((1L << total) - 1);
                _cachedGameMask = _cachedEmulatorMask = fullMask;
                _cachedAudioCoreMask = total >= 2 ? 2L : 1L;
                if (IntPtr.Size != 8) { _topologyInitialized = true; return; }
                GetLogicalProcessorInformationEx(RelationProcessorCore, IntPtr.Zero, ref len);
                if (len <= 0) { _topologyInitialized = true; return; }
                IntPtr buf = Marshal.AllocHGlobal(len);
                try
                {
                    if (!GetLogicalProcessorInformationEx(RelationProcessorCore, buf, ref len)) return;
                    byte[] effs = new byte[64]; long[] masks = new long[64];
                    byte maxEff = 0, minEff = 255; int count = 0;
                    for (int off = 0; off + 42 <= len && count < 64; )
                    {
                        int rel = Marshal.ReadInt32(buf, off), sz = Marshal.ReadInt32(buf, off + 4);
                        if (sz <= 0) break;
                        if (rel == RelationProcessorCore && Marshal.ReadInt16(buf, off + 40) == 0)
                        {
                            byte eff = Marshal.ReadByte(buf, off + 9); long m = Marshal.ReadInt64(buf, off + 32);
                            if (m != 0) { effs[count] = eff; masks[count++] = m; if (eff > maxEff) maxEff = eff; if (eff < minEff) minEff = eff; }
                        }
                        off += sz;
                    }
                    if (count == 0) return;
                    if (maxEff > minEff)
                    {
                        long pMask = 0, pAndEMask = 0, eCoreBit = 0; int pCoreCount = 0;
                        for (int i = 0; i < count; i++)
                        {
                            if (effs[i] == maxEff) { pMask |= masks[i]; pCoreCount++; }
                            if (effs[i] > minEff) pAndEMask |= masks[i];
                            if (effs[i] < maxEff && eCoreBit == 0) eCoreBit = (masks[i] & -masks[i]);
                        }
                        int pLogicals = CountMaskBits(pMask), pAndELogicals = CountMaskBits(pAndEMask);
                        if (eCoreBit != 0) _cachedAudioCoreMask = eCoreBit;
                        // Smart Hybrid Affinity: never starve 2-P-core laptops (Core Ultra 5 115U / 2P+8E).
                        _cachedGameMask = (pCoreCount >= 4 && pMask != 0) ? pMask : ((pAndELogicals >= 6 && pAndEMask != 0) ? pAndEMask : fullMask);
                        _cachedEmulatorMask = (pCoreCount >= 4 && pLogicals >= 8 && pMask != 0) ? pMask : ((pAndELogicals >= 6 && pAndEMask != 0) ? pAndEMask : fullMask);
                    }
                    else if (count >= 4)
                    {
                        long physMask = 0;
                        for (int i = 0; i < count; i++) physMask |= (masks[i] & -masks[i]);
                        _cachedGameMask = physMask != 0 ? physMask : fullMask;
                    }
                }
                catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                finally { Marshal.FreeHGlobal(buf); _topologyInitialized = true; }
            }
        }

        private static long ComputePerformanceCoreMask(bool isEmulator) { EnsureTopologyCached(); return isEmulator ? _cachedEmulatorMask : _cachedGameMask; }

        public static bool PinProcessToPhysicalPerformanceCores(string processName, out string message)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName(processName);
                if (procs == null || procs.Length == 0) { message = string.Format("{0} is not currently running. Will enforce P-Core affinity on launch.", processName); return true; }
                bool isEmulator = processName.IndexOf("HD-Player", StringComparison.OrdinalIgnoreCase) >= 0 || processName.IndexOf("BlueStacks", StringComparison.OrdinalIgnoreCase) >= 0;
                long mask = ComputePerformanceCoreMask(isEmulator); int pinned = 0;
                foreach (var p in procs)
                {
                    try { p.ProcessorAffinity = (IntPtr)mask; pinned++; }
                    catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                    finally { p.Dispose(); }
                }
                message = string.Format("Pinned {0} ({1} instance(s)) to optimal Performance Cores (mask 0x{2:X}).", processName, pinned, mask);
                return true;
            }
            catch (Exception ex) { message = "Affinity: " + ex.Message; return false; }
        }

        public static bool IsolateAudioDgThread(out string message)
        {
            try
            {
                Process[] audioProcs = Process.GetProcessesByName("audiodg");
                if (audioProcs == null || audioProcs.Length == 0) { message = "AudioDG service active in standard mode."; return true; }
                EnsureTopologyCached();
                long audioMask = _cachedAudioCoreMask != 0 ? _cachedAudioCoreMask : 2L;
                foreach (var p in audioProcs)
                {
                    try { p.ProcessorAffinity = (IntPtr)audioMask; p.PriorityClass = ProcessPriorityClass.High; }
                    catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
                    finally { p.Dispose(); }
                }
                message = string.Format("AudioDG engine isolated to dedicated secondary CPU Core (mask 0x{0:X}) with High priority.", audioMask);
                return true;
            }
            catch (Exception ex) { message = "Audio isolation: " + ex.Message; return false; }
        }

        private static void ApplyJsonValue(Dictionary<string, object> dict, string key, object value)
        {
            if (value == null) { dict[key] = ""; return; }
            if (value is bool || value is int || value is long || value is double || value is float) { dict[key] = value; return; }
            string s = value.ToString().Trim(); long lVal; double dVal;
            if (s.Equals("true", StringComparison.OrdinalIgnoreCase)) dict[key] = true;
            else if (s.Equals("false", StringComparison.OrdinalIgnoreCase)) dict[key] = false;
            else if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out lVal)) dict[key] = lVal;
            else if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out dVal)) dict[key] = dVal;
            else { if (s.Length >= 2 && s.StartsWith("\"") && s.EndsWith("\"")) s = s.Substring(1, s.Length - 2); dict[key] = s; }
        }

        public static string UpdateJsonSetting(string content, string key, object value)
        {
            if (string.IsNullOrEmpty(key)) return content ?? "{\r\n}";
            var single = new Dictionary<string, object>(1); single[key] = value;
            return UpdateJsonSettings(content, single);
        }

        public static string UpdateJsonSettings(string content, Dictionary<string, object> updates)
        {
            if (updates == null || updates.Count == 0) return content ?? "{\r\n}";
            Dictionary<string, object> dict = null;
            if (!string.IsNullOrWhiteSpace(content))
                try { dict = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(content); }
                catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
            if (dict == null) dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in updates) if (!string.IsNullOrEmpty(kvp.Key)) ApplyJsonValue(dict, kvp.Key, kvp.Value);
            return SerializeFormattedJson(dict);
        }

        public static string SerializeFormattedJson(Dictionary<string, object> dict)
        {
            var sb = new StringBuilder();
            sb.AppendLine("{");
            int i = 0, count = dict.Count;
            foreach (var kvp in dict)
            {
                i++;
                sb.Append("  \"").Append(kvp.Key).Append("\": ");
                if (kvp.Value is bool) sb.Append((bool)kvp.Value ? "true" : "false");
                else if (kvp.Value is int || kvp.Value is long || kvp.Value is short || kvp.Value is byte) sb.Append(kvp.Value.ToString());
                else if (kvp.Value is double || kvp.Value is float || kvp.Value is decimal)
                    sb.Append(string.Format(CultureInfo.InvariantCulture, "{0}", kvp.Value));
                else sb.Append("\"").Append((kvp.Value != null ? kvp.Value.ToString() : "").Replace("\"", "\\\"")).Append("\"");
                if (i < count) sb.Append(",");
                sb.AppendLine();
            }
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static bool HasRegistryValueMatch(string subKey, string exeName, params string[] tokens)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(subKey))
                {
                    if (key == null) return false;
                    foreach (string valName in key.GetValueNames())
                    {
                        if (!valName.EndsWith(exeName, StringComparison.OrdinalIgnoreCase)) continue;
                        object val = key.GetValue(valName);
                        if (val == null) continue;
                        string s = val.ToString();
                        foreach (string tok in tokens) if (s.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                    }
                }
            }
            catch (Exception exDiag) { Debug.WriteLine(exDiag.Message); }
            return false;
        }

        public static bool IsFsoBypassActive(string exeName) { return HasRegistryValueMatch(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", exeName, "HIGHDPIAWARE", "DISABLEDXMAXIMIZEDWINDOWEDMODE"); }
        public static bool IsGpuPreferenceActive(string exeName) { return HasRegistryValueMatch(@"Software\Microsoft\DirectX\UserGpuPreferences", exeName, "GpuPreference=2"); }

        public static string RegexReplaceOrInsert(string content, string key, string value)
        {
            if (string.IsNullOrEmpty(content)) content = "";
            string trimmed = content.Trim();
            if (trimmed.StartsWith("{") || key.StartsWith("FFlag") || key.StartsWith("DFInt") || key.StartsWith("FInt") || key.StartsWith("DFFlag"))
                return UpdateJsonSetting(content, key, value);
            if (key.StartsWith("bst.") && !value.StartsWith("\"")) value = "\"" + value + "\"";
            if (content.IndexOf(key, StringComparison.Ordinal) >= 0)
            {
                Regex rx = GetCachedRegex(@"(?m)^(" + Regex.Escape(key) + @"=)(.*)", RegexOptions.None);
                bool matched = false;
                string updated = rx.Replace(content, delegate(Match m) { matched = true; return m.Groups[1].Value + value; });
                if (matched) return updated;
            }
            return key.StartsWith("bst.") ? content : (content + "\r\n" + key + "=" + value);
        }
    }
}
