using System;
using System.IO;

namespace ZenithOptimizer.Services.Launcher
{
    public static class BlueStacksDetector
    {
        private static readonly string[] BsCandidates = new string[]
        {
            @"C:\Program Files\BlueStacks_nxt\HD-Player.exe",
            @"C:\Program Files (x86)\BlueStacks_nxt\HD-Player.exe",
            @"C:\Program Files\BlueStacks\HD-Player.exe"
        };

        public static bool DetectBlueStacks(out string detectedPath)
        {
            detectedPath = null;
            string sc = StandaloneGameDetector.FindShortcut("Mobile Legends Bang Bang", "Mobile Legends", "BlueStacks 5", "BlueStacks");
            if (!string.IsNullOrEmpty(sc))
            {
                detectedPath = sc;
                return true;
            }

            for (int i = 0; i < BsCandidates.Length; i++)
            {
                if (File.Exists(BsCandidates[i]))
                {
                    detectedPath = BsCandidates[i];
                    return true;
                }
            }

            try
            {
                string installDir = BlueStacksOptimizer.ResolveInstallDirectory();
                if (!string.IsNullOrEmpty(installDir))
                {
                    string exe = Path.Combine(installDir, "HD-Player.exe");
                    if (File.Exists(exe))
                    {
                        detectedPath = exe;
                        return true;
                    }
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }

            return false;
        }
    }
}
