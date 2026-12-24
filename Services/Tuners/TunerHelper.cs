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

        private static readonly object _topologyLock = new object(), _exeCacheLock = new object();
        private static bool _topologyInitialized;
        private static long _cachedGameMask, _cachedEmulatorMask, _cachedAudioCoreMask;
        private static readonly Dictionary<string, string> _exePathCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Regex NextSectionRegex = new Regex(@"(?m)^\[[^\]]+\]", RegexOptions.Compiled);
        private static readonly ConcurrentDictionary<string, Regex> _regexCache = new ConcurrentDictionary<string, Regex>(StringComparer.Ordinal);

        [DllImport("dnsapi.dll", EntryPoint = "DnsFlushResolverCache")] private static extern int DnsFlushResolverCache();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr hObject);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetLogicalProcessorInformationEx(int relationshipType, IntPtr buffer, ref int returnedLength);

        private static Regex GetCachedRegex(string pattern, RegexOptions opts)
        {
            string ck = ((int)opts).ToString(CultureInfo.InvariantCulture) + ":" + pattern;
            Regex rx;
            if (_regexCache.TryGetValue(ck, out rx)) return rx;
            if (_regexCache.Count >= 256) _regexCache.Clear();
            return (_regexCache[ck] = new Regex(pattern, opts));
        }

        public static bool IsProcessRunning(string processBaseName)
        {
            if (string.IsNullOrWhiteSpace(processBaseName)) return false;
            try
            {
                Process[] procs = Process.GetProcessesByName(processBaseName);
                bool running = procs != null && procs.Length > 0;
                if (procs != null) foreach (var p in procs) try { p.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                return running;
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
        }

        public static void WriteFileAtomic(string path, string content)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentNullException("path");
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            try
            {
                File.WriteAllText(tmp, content);
                if (!File.Exists(path)) { File.Move(tmp, path); return; }
                try { File.Replace(tmp, path, null); }
                catch (Exception ex) { Debug.WriteLine(ex.Message); File.Copy(tmp, path, true); File.Delete(tmp); }
            }
            finally { if (File.Exists(tmp) && File.Exists(path)) try { File.Delete(tmp); } catch (Exception ex) { Debug.WriteLine(ex.Message); } }
        }

        public static void BackupConfig(string path)
        {
            try { if (!string.IsNullOrEmpty(path) && File.Exists(path) && !File.Exists(path + ".zenith.bak")) File.Copy(path, path + ".zenith.bak"); }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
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
            Match sec = content.IndexOf(section, StringComparison.OrdinalIgnoreCase) >= 0 ? GetCachedRegex(@"(?m)^\[\s*" + Regex.Escape(section) + @"\s*\]", RegexOptions.IgnoreCase).Match(content) : Match.Empty;
            if (!sec.Success)
            {
                string pfx = string.IsNullOrEmpty(content) || content.EndsWith("\n") ? "" : "\r\n";
                return content + pfx + "[" + section + "]\r\n" + key + "=" + value + "\r\n";
            }
            int bodyStart = sec.Index + sec.Length;
            Match next = NextSectionRegex.Match(content, bodyStart);
            int bodyLen = next.Success ? (next.Index - bodyStart) : (content.Length - bodyStart);
            string body = content.Substring(bodyStart, bodyLen);
            if (body.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                Regex keyRx = GetCachedRegex(@"(?m)^([ \t]*" + Regex.Escape(key) + @"[ \t]*=[ \t]*)(?:""[^""\r\n]*""|'[^'\r\n]*'|[+-]?\d+(?:\.\d+)?|true|false|[^\r\n]*)", RegexOptions.IgnoreCase);
                bool matched = false;
                string upd = keyRx.Replace(body, m => { matched = true; return m.Groups[1].Value + value; });
                if (matched) return content.Substring(0, bodyStart) + upd + content.Substring(bodyStart + bodyLen);
            }
            return content.Substring(0, bodyStart) + "\r\n" + key + "=" + value + content.Substring(bodyStart);
        }

        public static bool FlushSystemDns(out string message)
        {
            try { DnsFlushResolverCache(); message = "Windows DNS Resolver Cache flushed."; return true; }
            catch (Exception ex) { message = "DNS Flush: " + ex.Message; return false; }
        }

        public static string ResolveExecutableFullPath(string exePathOrName)
        {
            if (string.IsNullOrWhiteSpace(exePathOrName)) return null;
            string cleaned = exePathOrName.Trim().Trim('"');
            if (Path.IsPathRooted(cleaned)) return cleaned;
            lock (_exeCacheLock) { string c; if (_exePathCache.TryGetValue(cleaned, out c) && File.Exists(c)) return c; }

            string resolved = null;
            try
            {
                foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(cleaned)))
                {
                    IntPtr h = IntPtr.Zero;
                    try
                    {
                        if (resolved == null && (h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, p.Id)) != IntPtr.Zero)
                        {
                            var sb = new StringBuilder(1024); int sz = sb.Capacity;
                            if (QueryFullProcessImageName(h, 0, sb, ref sz) && sz > 0) resolved = sb.ToString();
                        }
                    }
                    catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    finally { if (h != IntPtr.Zero) CloseHandle(h); p.Dispose(); }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }

            if (string.IsNullOrEmpty(resolved)) resolved = ResolveKnownInstallPath(Path.GetFileName(cleaned));
            if (!string.IsNullOrEmpty(resolved) && File.Exists(resolved)) lock (_exeCacheLock) _exePathCache[cleaned] = resolved;
            return resolved;
        }

        private static string ResolveKnownInstallPath(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            try
            {
                foreach (string d in new[] { BlueStacksOptimizer.ResolveInstallDirectory(), @"C:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64", @"D:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64" })
                { string p = Path.Combine(d, fileName); if (File.Exists(p)) return p; }
                string rbxDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\Versions");
                if (fileName.Equals("RobloxPlayerBeta.exe", StringComparison.OrdinalIgnoreCase) && Directory.Exists(rbxDir))
                    foreach (string dir in Directory.GetDirectories(rbxDir)) { string p = Path.Combine(dir, fileName); if (File.Exists(p)) return p; }
                string[] steamRels = { @"steamapps\common\Counter-Strike Global Offensive\game\bin\win64\" + fileName, @"steamapps\common\TEKKEN 8\Polaris\Binaries\Win64\" + fileName, @"steamapps\common\TEKKEN 7\TekkenGame\Binaries\Win64\" + fileName };
                foreach (string lib in SteamGameDetector.GetSteamLibraryPaths())
                    foreach (string rel in steamRels) { string p = Path.Combine(lib, rel); if (File.Exists(p)) return p; }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return null;
        }

        private static bool SetExeReg(string subKey, string exe, string val, string label, string okFmt, out string message)
        {
            try
            {
                string full = ResolveExecutableFullPath(exe);
                if (string.IsNullOrEmpty(full)) { message = string.Format("Skipped {0} for {1}: full executable path not found.", label, exe); return true; }
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(subKey)) if (key != null) key.SetValue(full, val, RegistryValueKind.String);
                message = string.Format(okFmt, Path.GetFileName(full)); return true;
            }
            catch (Exception ex) { message = "Failed to set " + label + ": " + ex.Message; return false; }
        }

        public static bool SetWindowsGpuPreference(string exe, int pref, out string message)
        {
            return SetExeReg(@"Software\Microsoft\DirectX\UserGpuPreferences", exe, "GpuPreference=" + pref + ";", "DirectX GPU preference",
                "DirectX GPU preference set to " + (pref == 2 ? "High Performance (Dedicated GPU)" : "Power Saving") + " for {0}.", out message);
        }

        public static bool SetWindowsFullscreenOptimizationBypass(string exe, out string message)
        {
            return SetExeReg(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", exe, "~ HIGHDPIAWARE", "DirectFlip DPI flag",
                "DirectFlip presentation & high-DPI scaling enabled for {0}.", out message);
        }

        public static void DeleteRegistryValuesByExe(string subKey, string exeFileName)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(subKey, true))
                    if (key != null)
                        foreach (string v in key.GetValueNames())
                            if (v.Equals(exeFileName, StringComparison.OrdinalIgnoreCase) || v.EndsWith("\\" + exeFileName, StringComparison.OrdinalIgnoreCase))
                                key.DeleteValue(v, false);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
        }

        private static int CountBits(long mask) { ulong u = (ulong)mask; int b = 0; while (u != 0) { u &= u - 1; b++; } return b; }

        private static void EnsureTopologyCached()
        {
            if (_topologyInitialized) return;
            lock (_topologyLock)
            {
                if (_topologyInitialized) return;
                int total = Math.Min(Environment.ProcessorCount, 64), len = 0;
                long full = total >= 64 ? -1L : ((1L << total) - 1);
                _cachedGameMask = _cachedEmulatorMask = full; _cachedAudioCoreMask = total >= 2 ? 2L : 1L;
                if (IntPtr.Size != 8) { _topologyInitialized = true; return; }
                GetLogicalProcessorInformationEx(RelationProcessorCore, IntPtr.Zero, ref len);
                if (len <= 0) { _topologyInitialized = true; return; }
                IntPtr buf = Marshal.AllocHGlobal(len);
                try
                {
                    if (!GetLogicalProcessorInformationEx(RelationProcessorCore, buf, ref len)) return;
                    byte[] effs = new byte[64]; long[] masks = new long[64];
                    byte maxEff = 0, minEff = 255; int count = 0;
                    for (int off = 0; off + 42 <= len && count < 64;)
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
                        long pMask = 0, peMask = 0, eBit = 0; int pCores = 0;
                        for (int i = 0; i < count; i++)
                        {
                            if (effs[i] == maxEff) { pMask |= masks[i]; pCores++; }
                            if (effs[i] > minEff) peMask |= masks[i];
                            if (effs[i] < maxEff && eBit == 0) eBit = masks[i] & -masks[i];
                        }
                        int pLog = CountBits(pMask), peLog = CountBits(peMask);
                        if (eBit != 0) _cachedAudioCoreMask = eBit;
                        _cachedGameMask = (pCores >= 4 && pMask != 0) ? pMask : ((peLog >= 6 && peMask != 0) ? peMask : full);
                        _cachedEmulatorMask = (pCores >= 4 && pLog >= 8 && pMask != 0) ? pMask : ((peLog >= 6 && peMask != 0) ? peMask : full);
                    }
                    else if (count >= 4)
                    {
                        long phys = 0; for (int i = 0; i < count; i++) phys |= (masks[i] & -masks[i]);
                        _cachedGameMask = phys != 0 ? phys : full;
                    }
                }
                catch (Exception ex) { Debug.WriteLine(ex.Message); }
                finally { Marshal.FreeHGlobal(buf); _topologyInitialized = true; }
            }
        }

        public static bool PinProcessToPhysicalPerformanceCores(string procName, out string message)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName(procName);
                if (procs == null || procs.Length == 0) { message = procName + " is not running. Will enforce P-Core affinity on launch."; return true; }
                EnsureTopologyCached();
                bool isEmu = procName.IndexOf("HD-Player", StringComparison.OrdinalIgnoreCase) >= 0 || procName.IndexOf("BlueStacks", StringComparison.OrdinalIgnoreCase) >= 0;
                long mask = isEmu ? _cachedEmulatorMask : _cachedGameMask; int pinned = 0;
                foreach (var p in procs) { try { p.ProcessorAffinity = (IntPtr)mask; pinned++; } catch (Exception ex) { Debug.WriteLine(ex.Message); } finally { p.Dispose(); } }
                message = string.Format("Pinned {0} ({1} instance(s)) to Performance Cores (mask 0x{2:X}).", procName, pinned, mask); return true;
            }
            catch (Exception ex) { message = "Affinity: " + ex.Message; return false; }
        }

        public static bool IsolateAudioDgThread(out string message)
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("audiodg");
                if (procs == null || procs.Length == 0) { message = "AudioDG service active in standard mode."; return true; }
                EnsureTopologyCached();
                long mask = _cachedAudioCoreMask != 0 ? _cachedAudioCoreMask : 2L;
                foreach (var p in procs) { try { p.ProcessorAffinity = (IntPtr)mask; p.PriorityClass = ProcessPriorityClass.High; } catch (Exception ex) { Debug.WriteLine(ex.Message); } finally { p.Dispose(); } }
                message = string.Format("AudioDG isolated to Core mask 0x{0:X} at High priority.", mask); return true;
            }
            catch (Exception ex) { message = "Audio isolation: " + ex.Message; return false; }
        }

        private static void ApplyJsonValue(Dictionary<string, object> dict, string key, object value)
        {
            if (value == null) { dict[key] = ""; return; }
            if (value is bool || value is int || value is long || value is double || value is float) { dict[key] = value; return; }
            string s = value.ToString().Trim(); long lv; double dv;
            if (s.Equals("true", StringComparison.OrdinalIgnoreCase)) dict[key] = true;
            else if (s.Equals("false", StringComparison.OrdinalIgnoreCase)) dict[key] = false;
            else if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out lv)) dict[key] = lv;
            else if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out dv)) dict[key] = dv;
            else { if (s.Length >= 2 && s.StartsWith("\"") && s.EndsWith("\"")) s = s.Substring(1, s.Length - 2); dict[key] = s; }
        }

        public static string UpdateJsonSetting(string content, string key, object value)
        {
            if (string.IsNullOrEmpty(key)) return content ?? "{\r\n}";
            return UpdateJsonSettings(content, new Dictionary<string, object>(1) { { key, value } });
        }

        public static string UpdateJsonSettings(string content, Dictionary<string, object> updates)
        {
            if (updates == null || updates.Count == 0) return content ?? "{\r\n}";
            Dictionary<string, object> dict = null;
            if (!string.IsNullOrWhiteSpace(content))
                try { dict = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(content); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
            if (dict == null) dict = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in updates) if (!string.IsNullOrEmpty(kv.Key)) ApplyJsonValue(dict, kv.Key, kv.Value);
            return SerializeFormattedJson(dict);
        }

        public static string SerializeFormattedJson(Dictionary<string, object> dict)
        {
            var sb = new StringBuilder("{\r\n");
            int i = 0, n = dict.Count;
            foreach (var kv in dict)
            {
                i++; sb.Append("  \"").Append(kv.Key).Append("\": ");
                if (kv.Value is bool) sb.Append((bool)kv.Value ? "true" : "false");
                else if (kv.Value is int || kv.Value is long || kv.Value is short || kv.Value is byte) sb.Append(kv.Value);
                else if (kv.Value is double || kv.Value is float || kv.Value is decimal) sb.AppendFormat(CultureInfo.InvariantCulture, "{0}", kv.Value);
                else sb.Append("\"").Append((kv.Value != null ? kv.Value.ToString() : "").Replace("\"", "\\\"")).Append("\"");
                sb.AppendLine(i < n ? "," : "");
            }
            return sb.AppendLine("}").ToString();
        }

        private static bool HasRegistryValueMatch(string subKey, string exeName, params string[] tokens)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(subKey))
                    if (key != null)
                        foreach (string vn in key.GetValueNames())
                        {
                            if (!vn.EndsWith(exeName, StringComparison.OrdinalIgnoreCase)) continue;
                            string s = Convert.ToString(key.GetValue(vn));
                            foreach (string tok in tokens) if (s.IndexOf(tok, StringComparison.OrdinalIgnoreCase) >= 0) return true;
                        }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return false;
        }

        public static bool IsFsoBypassActive(string exeName) { return HasRegistryValueMatch(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", exeName, "HIGHDPIAWARE", "DISABLEDXMAXIMIZEDWINDOWEDMODE"); }
        public static bool IsGpuPreferenceActive(string exeName) { return HasRegistryValueMatch(@"Software\Microsoft\DirectX\UserGpuPreferences", exeName, "GpuPreference=2"); }

        public static string RegexReplaceOrInsert(string content, string key, string value)
        {
            if (string.IsNullOrEmpty(content)) content = "";
            if (content.Trim().StartsWith("{") || key.StartsWith("FFlag") || key.StartsWith("DFInt") || key.StartsWith("FInt") || key.StartsWith("DFFlag"))
                return UpdateJsonSetting(content, key, value);
            if (key.StartsWith("bst.") && !value.StartsWith("\"")) value = "\"" + value + "\"";
            if (content.IndexOf(key, StringComparison.Ordinal) >= 0)
            {
                bool matched = false;
                string upd = GetCachedRegex(@"(?m)^(" + Regex.Escape(key) + @"=)(.*)", RegexOptions.None).Replace(content, m => { matched = true; return m.Groups[1].Value + value; });
                if (matched) return upd;
            }
            return key.StartsWith("bst.") ? content : (content + "\r\n" + key + "=" + value);
        }
    }
}
