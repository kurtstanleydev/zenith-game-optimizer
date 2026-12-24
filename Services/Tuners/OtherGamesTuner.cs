using System;

namespace ZenithOptimizer.Services.Tuners
{
    public class OtherGamesTuner : IGameTuner
    {
        public string GameId { get { return "other"; } }
        public string GameName { get { return "Universal Game Tuner"; } }

        public bool Apply(out string message) { return FlushDnsForOnlineMatch(out message); }
        public bool Restore(out string message) { message = "Universal configuration restored."; return true; }
        public string GetStatus() { return "Universal Esports Tuner Active"; }

        public bool ForceDedicatedGpuForGame(string exeName, out string message)
        {
            return TunerHelper.SetWindowsGpuPreference(exeName, 2, out message);
        }

        public bool DisableFullscreenOptimizationsForGame(string exeName, out string message)
        {
            return TunerHelper.SetWindowsFullscreenOptimizationBypass(exeName, out message);
        }

        public bool FlushDnsForOnlineMatch(out string message)
        {
            return TunerHelper.FlushSystemDns(out message);
        }
    }
}
