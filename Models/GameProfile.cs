using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Media;

namespace ZenithOptimizer.Models
{
    public class GameProfile
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Category { get; set; }
        public List<string> ProcessNames { get; set; }
        public string Description { get; set; }
        public string OptimizationBadge { get; set; }
        public string TargetPacing { get; set; }
        public bool IsActive { get; set; }
        public bool EnablePCoreAffinity { get; set; }
        public bool EnableHighPriority { get; set; }
        public bool EnableStandbyPurge { get; set; }
        public bool IsCustom { get; set; }
        public bool IsInstalled { get; set; }
        public string DetectedExecutablePath { get; set; }
        public bool IsFavorite { get; set; }
        [ScriptIgnore]
        public ImageSource IconImage { get; set; }

        public string PrimaryProcessName { get { return (ProcessNames != null && ProcessNames.Count > 0) ? ProcessNames[0] : (Id ?? "game"); } }

        public GameProfile()
        {
            ProcessNames = new List<string>();
            EnableHighPriority = true;
        }

        private static GameProfile Make(string id, string name, string cat, string badge, string pacing, string desc, bool highPrio, params string[] procs)
        {
            return new GameProfile { Id = id, Name = name, Category = cat, OptimizationBadge = badge, TargetPacing = pacing, Description = desc, EnableHighPriority = highPrio, ProcessNames = new List<string>(procs) };
        }

        public static List<GameProfile> GetDefaultProfiles()
        {
            return new List<GameProfile>
            {
                Make("bluestacks", "Mobile Legends (BlueStacks)", "Android Virtualization / MOBA", "0.5ms Timer / VM Safe", "60 / 120 FPS Smooth", "0.500ms low-latency timer & balanced AboveNormal priority. Preserves VM cores and guest RAM.", false, "HD-Player", "BlueStacksAppPlayer"),
                Make("valo", "Valorant", "Competitive Tactical FPS", "Vanguard-Safe / 0.5ms Timer", "Max Refresh (Uncapped)", "Riot Vanguard-safe OS scheduling, 0.500ms timer, and AboveNormal render thread priority.", false, "VALORANT-Win64-Shipping", "VALORANT"),
                Make("bloodborne", "Bloodborne", "Action RPG / Soulsborne", "Vulkan / 0.5ms Timer", "Smooth 60 FPS", "Vulkan draw-call latency optimization, 0.500ms kernel timer, and High priority for 60 FPS pacing.", true, "bb-probe", "Bloodborne", "Play Bloodborne"),
                Make("acu", "Assassin's Creed Unity", "Action-Adventure / Open World", "AnvilNext / 0.5ms Timer", "Stable 60 FPS", "AnvilNext engine scheduling and D3D11 draw-call optimization for stable crowd pacing.", true, "ACU", "acu"),
                Make("ac4bf", "Assassin's Creed IV: Black Flag", "Action-Adventure / Open World", "AnvilNext / 0.5ms Pacing", "Locked 60 FPS", "DirectX 11 rendering pipeline and low-latency thread dispatch.", true, "AC4BFSP", "AC4BFMP"),
                Make("magicchess", "Magic Chess: Go Go", "Strategy / Auto Battler", "Unity / 0.5ms Low-Jitter", "Smooth 60/120 FPS", "Unity GC latency mitigation and 0.500ms timer for responsive animations.", true, "MagicChessGoGo", "moontonmcgglauncher"),
                Make("lol", "League of Legends", "Competitive MOBA", "Priority Boost / 0.5ms Timer", "Stable 144/240+ FPS", "High scheduler priority and 0.500ms timer for stable teamfight responsiveness.", true, "League of Legends", "LeagueClientUx"),
                Make("tekken7", "Tekken 7", "Competitive Fighting Game", "Frame-Pacing / 0 Drop Lock", "Locked 60.00 FPS", "Strict 16.66ms frame pacing with minimized DPC and input queue latency.", true, "TekkenGame-Win64-Shipping", "TekkenGame"),
                Make("cs2", "Counter-Strike 2", "Esports Tactical Shooter", "Sub-Tick / 0.5ms Sync", "Max Refresh Rate", "Source 2 sub-tick sync and 0.500ms multimedia timer for minimal dispatch latency.", true, "cs2"),
                Make("roblox", "Roblox", "Multiplayer Action / Sandbox", "Smooth Controls / 0.5ms", "Smooth 60 / Uncapped FPS", "High priority, 0.500ms input pacing, and zero-drawback native FastFlag tuning.", true, "RobloxPlayerBeta", "RobloxPlayerLauncher"),
                Make("dota2", "Dota 2", "Competitive MOBA", "Instant Cast / 0.5ms", "Smooth 120+ FPS", "Source 2 rendering priority and low-latency input registration.", true, "dota2"),
                Make("minecraft", "Minecraft", "Sandbox / Survival", "Chunk Smooth / 0.5ms", "Smooth Framerate", "Reduces chunk loading stutter and GC pause latency with high priority and full power delivery.", true, "javaw", "Minecraft.Windows"),
                Make("wuwa", "Wuthering Waves", "Action RPG / Open World", "UE4 / ACE-Safe / 0.5ms", "Smooth 60 / 120 FPS", "Anti-Cheat Expert (ACE) safe OS scheduling, High-Perf GPU routing, and UE4 anti-stutter Engine.ini.", false, "Client-Win64-Shipping", "Wuthering Waves", "KRLauncher")
            };
        }
    }
}
