using System;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Security.Principal;
using Microsoft.Win32;

namespace ZenithOptimizer.Services
{
    public class NetworkOptimizer
    {
        private const string SystemProfileKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        private const string TcpInterfacesKey = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
        private static readonly bool _isAdmin = ComputeIsAdministrator();

        public bool IsAdministrator() { return _isAdmin; }

        private static bool ComputeIsAdministrator()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
        }

        public string TestPing(out long roundtripMs)
        {
            roundtripMs = -1;
            try
            {
                using (Ping p = new Ping())
                {
                    PingReply r = p.Send("1.1.1.1", 1500);
                    if (r != null && r.Status == IPStatus.Success)
                    {
                        roundtripMs = r.RoundtripTime;
                        string q = roundtripMs < 30 ? "Ultra-Low Ping (Esports Ready)" : (roundtripMs < 60 ? "Good Ping (Smooth)" : "Moderate Ping");
                        return string.Format("{0} ms • {1}", roundtripMs, q);
                    }
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return "Unable to test ping. Check your internet connection.";
        }

        public string BenchmarkConnection(string host, out long avgPing, out long jitterMs, out int packetLossPercent)
        {
            avgPing = -1; jitterMs = 0; packetLossPercent = 100;
            if (string.IsNullOrEmpty(host)) host = "1.1.1.1";

            long totalMs = 0, minMs = long.MaxValue, maxMs = long.MinValue;
            int ok = 0;
            const int samples = 4;
            try
            {
                using (Ping p = new Ping())
                {
                    for (int i = 0; i < samples; i++)
                    {
                        try
                        {
                            PingReply r = p.Send(host, 1200);
                            if (r != null && r.Status == IPStatus.Success)
                            {
                                ok++; totalMs += r.RoundtripTime;
                                if (r.RoundtripTime < minMs) minMs = r.RoundtripTime;
                                if (r.RoundtripTime > maxMs) maxMs = r.RoundtripTime;
                            }
                        }
                        catch (Exception ex) { Debug.WriteLine(ex.Message); }
                    }
                }

                if (ok > 0)
                {
                    avgPing = totalMs / ok;
                    jitterMs = maxMs >= minMs ? (maxMs - minMs) : 0;
                    packetLossPercent = (int)Math.Round(((double)(samples - ok) / samples) * 100.0);
                    string rating = (avgPing > 100 || packetLossPercent > 10) ? "Moderate / High Latency"
                        : ((avgPing > 60 || jitterMs > 15 || packetLossPercent > 0) ? "Good (Minor Jitter)" : "Esports Ready (Flawless)");
                    return string.Format("{0} ms avg (Min: {1}ms, Max: {2}ms, Jitter: ±{3}ms, Loss: {4}%) • {5}",
                        avgPing, minMs, maxMs, jitterMs, packetLossPercent, rating);
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); }
            return "Ping test timed out. Verify your internet connection.";
        }

        private static bool HasConfiguredIp(RegistryKey adapter)
        {
            object ip = adapter.GetValue("IPAddress");
            if (ip is string[])
            {
                foreach (string s in (string[])ip) if (!string.IsNullOrWhiteSpace(s) && s != "0.0.0.0") return true;
            }
            else if (ip is string && !string.IsNullOrWhiteSpace((string)ip) && ((string)ip).Trim() != "0.0.0.0") return true;

            object dhcp = adapter.GetValue("DhcpIPAddress");
            return dhcp is string && !string.IsNullOrWhiteSpace((string)dhcp) && ((string)dhcp).Trim() != "0.0.0.0";
        }

        public bool IsOptimized()
        {
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(SystemProfileKey))
                {
                    object val = key != null ? key.GetValue("NetworkThrottlingIndex") : null;
                    return val is int && (int)val == unchecked((int)0xFFFFFFFF);
                }
            }
            catch (Exception ex) { Debug.WriteLine(ex.Message); return false; }
        }

        public bool ApplyNetworkOptimizations(out string message)
        {
            if (!IsAdministrator()) { message = "Administrator privileges required to update network registry keys."; return false; }
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(SystemProfileKey, true))
                {
                    if (key != null)
                    {
                        key.SetValue("NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord);
                        key.SetValue("SystemResponsiveness", 0, RegistryValueKind.DWord);
                    }
                }
                using (RegistryKey ifaces = Registry.LocalMachine.OpenSubKey(TcpInterfacesKey, true))
                {
                    if (ifaces != null)
                        foreach (string sub in ifaces.GetSubKeyNames())
                            using (RegistryKey ad = ifaces.OpenSubKey(sub, true))
                                if (ad != null && HasConfiguredIp(ad))
                                {
                                    ad.SetValue("TcpAckFrequency", 1, RegistryValueKind.DWord);
                                    ad.SetValue("TCPNoDelay", 1, RegistryValueKind.DWord);
                                    ad.SetValue("TcpDelAckTicks", 0, RegistryValueKind.DWord);
                                }
                }
                message = "Low-latency network optimization active (TCPNoDelay & unthrottled multimedia network throughput).";
                return true;
            }
            catch (Exception ex) { message = "Failed to apply network tweaks: " + ex.Message; return false; }
        }

        public bool RestoreDefaultNetworkSettings(out string message)
        {
            if (!IsAdministrator()) { message = "Administrator privileges required to restore network settings."; return false; }
            try
            {
                using (RegistryKey key = Registry.LocalMachine.OpenSubKey(SystemProfileKey, true))
                {
                    if (key != null)
                    {
                        key.SetValue("NetworkThrottlingIndex", 10, RegistryValueKind.DWord);
                        key.SetValue("SystemResponsiveness", 20, RegistryValueKind.DWord);
                    }
                }
                using (RegistryKey ifaces = Registry.LocalMachine.OpenSubKey(TcpInterfacesKey, true))
                {
                    if (ifaces != null)
                        foreach (string sub in ifaces.GetSubKeyNames())
                            using (RegistryKey ad = ifaces.OpenSubKey(sub, true))
                                if (ad != null)
                                {
                                    try { ad.DeleteValue("TcpAckFrequency", false); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                                    try { ad.DeleteValue("TCPNoDelay", false); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                                    try { ad.DeleteValue("TcpDelAckTicks", false); } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                                }
                }
                message = "Windows network defaults restored successfully.";
                return true;
            }
            catch (Exception ex) { message = "Failed to restore defaults: " + ex.Message; return false; }
        }
    }
}
