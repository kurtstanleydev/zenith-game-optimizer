using System;
using System.Windows;
using System.Windows.Controls;
using ZenithOptimizer.Models;
using ZenithOptimizer.Services;
using ZenithOptimizer.UI;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private bool IsToolActive(string name) { return _toolActiveStates.ContainsKey(name) && _toolActiveStates[name]; }

        private void AddTimerTool(WrapPanel grid, TextBlock statusLabel, string label, string tip, string activeMsg)
        {
            grid.Children.Add(CreateToolButton(label, () =>
            {
                _monitorService.TimerEngine.EnableHighResolution();
                statusLabel.Text = activeMsg; Log(activeMsg);
            }, true, tip, () => _monitorService.TimerEngine.IsHighResolutionActive, () =>
            {
                _monitorService.TimerEngine.RestoreResolution();
                statusLabel.Text = "Standard timer resolution restored."; Log(statusLabel.Text);
            }));
        }

        private void AddPriorityTool(WrapPanel grid, TextBlock statusLabel, GameProfile profile, string label, string tip, bool trackState = false)
        {
            grid.Children.Add(CreateToolButton(label, () =>
            {
                string msg; _monitorService.ForceOptimizeGame(profile, true, out msg);
                statusLabel.Text = msg; Log(msg);
            }, true, tip, trackState ? (Func<bool>)(() => IsToolActive(label)) : null));
        }

        private void AddMemoryTrimTool(WrapPanel grid, TextBlock statusLabel, string label, string tip, bool trimSelf = false)
        {
            grid.Children.Add(CreateToolButton(label, () =>
            {
                if (trimSelf) _monitorService.MemoryService.TrimSelfMemory();
                long freed = _monitorService.MemoryService.PurgeSafeBackgroundMemory();
                statusLabel.Text = string.Format("Trimmed {0:N0} MB of inactive background memory.", freed / (1024 * 1024));
                Log(statusLabel.Text);
            }, false, tip));
        }

        private void AddGpuTool(WrapPanel grid, TextBlock statusLabel, GameProfile profile, string fallbackExe)
        {
            grid.Children.Add(CreateToolButton("Dedicated GPU Preference", () =>
            {
                string msg;
                string exe = !string.IsNullOrEmpty(profile.DetectedExecutablePath) && profile.DetectedExecutablePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    ? profile.DetectedExecutablePath : fallbackExe;
                _monitorService.GameTuner.ForceDedicatedGpuForGame(exe, out msg);
                statusLabel.Text = msg; Log(msg);
            }, true, "Enforces high-performance discrete GPU in Windows Graphics Preferences"));
        }

        private void AddMousePacingTool(WrapPanel grid, TextBlock statusLabel)
        {
            const string label = "1:1 Raw Mouse Pacing";
            grid.Children.Add(CreateToolButton(label, () =>
            {
                string msg; _monitorService.GameTuner.EnforceRawMouseInputPacing(out msg);
                statusLabel.Text = msg; Log(msg);
            }, true, "Removes Windows dynamic mouse acceleration curves", () => IsToolActive(label), () =>
            {
                string msg; _monitorService.GameTuner.RestoreMouseInputPacing(out msg);
                statusLabel.Text = msg; Log(msg);
            }));
        }

        private Border BuildGameSpecificToolsPanel(GameProfile profile)
        {
            var panel = new Border
            {
                Background = FrozenTheme.ToolsPanelBg, BorderBrush = FrozenTheme.BorderSubtle,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed
            };
            var content = new StackPanel();
            var statusLabel = new TextBlock
            {
                Text = "Select an optimization to apply or toggle.", FontSize = 11.5,
                Foreground = FrozenTheme.TextSecondary, Margin = new Thickness(0, 0, 0, 10), TextWrapping = TextWrapping.Wrap
            };
            content.Children.Add(statusLabel);
            var grid = new WrapPanel();

            switch (profile.Id)
            {
                case "bluestacks":
                    GameSpecificTunerService.ProtectUserKeymaps();
                    grid.Children.Add(CreateToolButton("Force Discrete GPU", () => { string m; _monitorService.GameTuner.ForceBlueStacksHighPerformanceGpu(out m); statusLabel.Text = m; Log(m); }, true, "Enforces high-performance discrete GPU in Windows Graphics Preferences", () => IsToolActive("Force Discrete GPU")));
                    grid.Children.Add(CreateToolButton("DirectFlip High-DPI Presentation", () => { string m; Services.Tuners.TunerHelper.SetWindowsFullscreenOptimizationBypass(@"C:\Program Files\BlueStacks_nxt\HD-Player.exe", out m); statusLabel.Text = m; Log(m); }, true, "Enables DirectFlip presentation and high-DPI scaling for crisp Alt+Tab", () => IsToolActive("DirectFlip High-DPI Presentation")));
                    grid.Children.Add(CreateToolButton("High I/O Priority (IFEO)", () => { string m; _monitorService.GameTuner.ElevateBlueStacksIoPriority(out m); statusLabel.Text = m; Log(m); }, true, "Elevates HD-Player.exe I/O priority for faster asset streaming", () => IsToolActive("High I/O Priority (IFEO)")));
                    AddTimerTool(grid, statusLabel, "0.500ms Kernel Timer", "Engages 0.500ms multimedia timer for smooth frame pacing", "Kernel timer locked to 0.500ms precision");
                    grid.Children.Add(CreateToolButton("Unpark CPU Cores", () => { string m; _monitorService.PowerService.UnparkCpuCores(out m); statusLabel.Text = m; Log(m); }, true, "Keeps CPU cores at 100% active state", () => IsToolActive("Unpark CPU Cores")));
                    AddMousePacingTool(grid, statusLabel);
                    grid.Children.Add(CreateToolButton("Shrink Virtual Disk (VHD)", () => { long f; string m; _monitorService.BlueStacksService.CompactVirtualDisk(out f, out m); statusLabel.Text = m; Log(m); }, true, "Safely compacts Data.vhdx to reclaim unallocated SSD space"));
                    grid.Children.Add(CreateToolButton("Restore Original Backup", () => { string m; _monitorService.BlueStacksService.RestoreConfig(out m); statusLabel.Text = m; Log(m); }, false, "Restores BlueStacks OS settings to defaults"));
                    break;

                case "roblox":
                    grid.Children.Add(CreateToolButton("Zero-Drawback Roblox Engine & RAM Turbo", () => { string m; _monitorService.GameTuner.ApplyRobloxZeroDrawbackPerformanceSuite(out m); statusLabel.Text = m; Log(m); }, true, "240 FPS cap, GPU light culling, RAM texture streaming, 262KB net buffer with zero visual defects",
                        () => IsToolActive("Zero-Drawback Roblox Engine & RAM Turbo") || _monitorService.GameTuner.IsRobloxZeroDrawbackPerformanceSuiteActive(),
                        () => { string m; _monitorService.GameTuner.RestoreRobloxZeroDrawbackPerformanceSuite(out m); statusLabel.Text = m; Log(m); }));
                    grid.Children.Add(CreateToolButton("On-Screen FPS & Frametime Meter [F10]", () => { FpsMeterOverlay.Instance.Toggle(); statusLabel.Text = FpsMeterOverlay.Instance.IsVisible ? "On-Screen FPS & Frametime Meter Active [F10]." : "On-Screen FPS Meter Closed."; Log(statusLabel.Text); }, true, "On-screen FPS, frametime ms, and 1% low telemetry [F10]", () => FpsMeterOverlay.Instance.IsVisible, () => { if (FpsMeterOverlay.Instance.IsVisible) FpsMeterOverlay.Instance.Toggle(); statusLabel.Text = "On-Screen FPS Meter Closed."; Log(statusLabel.Text); }));
                    if (_fpsLockStateHandler != null) FpsMeterOverlay.Instance.OnLockStateChanged -= _fpsLockStateHandler;
                    _fpsLockStateHandler = (unlocked) => Dispatcher.BeginInvoke((Action)(() => { if (FpsMeterOverlay.Instance.IsVisible) statusLabel.Text = unlocked ? "FPS Meter Draggable [Ctrl+F10 to lock]." : "FPS Meter Click-Through Active [Ctrl+F10 to unlock]."; }));
                    FpsMeterOverlay.Instance.OnLockStateChanged += _fpsLockStateHandler;
                    grid.Children.Add(CreateToolButton("Auction Sweet-Spot Sniper HUD", () => { RobloxSniperOverlay.Instance.Toggle(); statusLabel.Text = RobloxSniperOverlay.Instance.IsVisible ? "Roblox Sniper HUD Active." : "Roblox Sniper HUD Closed."; Log(statusLabel.Text); }, true, "Toggles optical sweet-spot bid sniper HUD [F9]", () => RobloxSniperOverlay.Instance.IsVisible, () => { if (RobloxSniperOverlay.Instance.IsVisible) RobloxSniperOverlay.Instance.Toggle(); statusLabel.Text = "Roblox Sniper HUD Closed."; Log(statusLabel.Text); }));
                    grid.Children.Add(CreateToolButton("Sniper Compact HUD Mode [Ctrl+F9]", () => { RobloxSniperOverlay.Instance.ToggleCompactMode(); statusLabel.Text = RobloxSniperOverlay.Instance.IsCompactMode ? "Sniper Compact Micro-Pill HUD Active." : "Sniper Full HUD Panel Expanded."; Log(statusLabel.Text); }, true, "Toggles compact micro-pill HUD [Ctrl+F9]", () => RobloxSniperOverlay.Instance.IsCompactMode, () => { RobloxSniperOverlay.Instance.SetCompactMode(false); statusLabel.Text = "Sniper Full HUD Panel Expanded."; Log(statusLabel.Text); }));
                    grid.Children.Add(CreateToolButton("Roblox Native In-Game FPS Display", () => { string m; _monitorService.GameTuner.EnableNativeFpsDisplay(out m); statusLabel.Text = m; Log(m); }, true, "Enables Roblox built-in FPS counter flag", () => IsToolActive("Roblox Native In-Game FPS Display")));
                    grid.Children.Add(CreateToolButton("Unlock Draw Distance & Clear Fog", () => { string m; _monitorService.GameTuner.UnlockStorageHuntersRenderDistance(out m); statusLabel.Text = m; Log(m); }, true, "Unlocks 100,000 studs draw distance in Storage Hunters", () => IsToolActive("Unlock Draw Distance & Clear Fog") || _monitorService.GameTuner.IsStorageHuntersRenderDistanceUnlocked(), () => { string m; _monitorService.GameTuner.RestoreRobloxRenderDistance(out m); statusLabel.Text = m; Log(m); }));
                    AddMousePacingTool(grid, statusLabel);
                    AddMemoryTrimTool(grid, statusLabel, "Trim Inactive Working RAM", "Safely flushes standby memory pages");
                    break;

                case "valo":
                case "valorant":
                    grid.Children.Add(CreateToolButton("Fix Alt+Tab Black Screen (DirectFlip)", () => { string m; _monitorService.GameTuner.FixValorantAltTabBlackScreen(out m); statusLabel.Text = m; Log(m); }, true, "DirectFlip borderless Alt+Tab fix", () => IsToolActive("Fix Alt+Tab Black Screen (DirectFlip)")));
                    AddTimerTool(grid, statusLabel, "0.500ms Multimedia Timer", "Locks system timer to 0.500ms precision", "Kernel timer locked to 0.500ms precision");
                    grid.Children.Add(CreateToolButton("Verify Vanguard Safety", () => { string m = _monitorService.GameTuner.GetVanguardSafetyAssurance(); statusLabel.Text = m; Log(m); }, false, "Verifies zero DLL hooks and Vanguard compliance"));
                    break;

                case "lol":
                    grid.Children.Add(CreateToolButton("Optimize Teamfight Config", () => { string m; _monitorService.GameTuner.OptimizeLeagueGameConfig(out m); statusLabel.Text = m; Log(m); }, true, "Disables VSync, HUD animations, and character inking in game.cfg"));
                    AddPriorityTool(grid, statusLabel, profile, "AboveNormal CPU Priority", "Grants League top scheduler priority in teamfights");
                    AddMemoryTrimTool(grid, statusLabel, "Trim Working Set Memory", "Frees background memory without touching active League client");
                    break;

                case "tekken7":
                    grid.Children.Add(CreateToolButton("Lock 60 FPS Frame Pacing", () => { string m; _monitorService.GameTuner.LockTekken60FpsFramePacing(out m); statusLabel.Text = m; Log(m); }, true, "Enforces DirectFlip swapchain pacing"));
                    grid.Children.Add(CreateToolButton("Minimise DPC Latency", () => { string m; _monitorService.GameTuner.MinimiseDpcLatency(out m); statusLabel.Text = m; Log(m); }, true, "Elevates MMCSS Gaming priority to prevent combo dropouts"));
                    grid.Children.Add(CreateToolButton("AudioDG Priority Shield", () => { _monitorService.SystemTweaks.StabilizeAudioEngine(); statusLabel.Text = "AudioDG isolated at High Priority"; Log(statusLabel.Text); }, false, "Prevents audio buffer underruns"));
                    break;

                case "cs2":
                    AddTimerTool(grid, statusLabel, "Lock 0.500ms Timer Resolution", "Eliminates sub-tick dispatch variance in CS2", "Windows kernel timer locked to 0.500ms precision");
                    grid.Children.Add(CreateToolButton("Unpark CPU Cores", () => { string m; _monitorService.PowerService.UnparkCpuCores(out m); statusLabel.Text = m; Log(m); }, true, "Keeps physical cores at max clock", () => IsToolActive("Unpark CPU Cores")));
                    AddPriorityTool(grid, statusLabel, profile, "High Scheduling Priority", "Sets cs2.exe scheduler priority to High", true);
                    break;

                case "acu":
                case "acunity":
                    AddPriorityTool(grid, statusLabel, profile, "AnvilNext High Thread Priority", "Grants AnvilNext 2.0 engine threads high priority", true);
                    grid.Children.Add(CreateToolButton("Bypass DWM Composition", () => { string m; _monitorService.SystemTweaks.SetGameDvrDisabled(true, out m); statusLabel.Text = m; Log(m); }, true, "Reduces presentation queue latency", () => IsToolActive("Bypass DWM Composition")));
                    break;

                case "dota2":
                    AddPriorityTool(grid, statusLabel, profile, "DirectX 11 / Vulkan High Priority", "Grants Dota 2 top scheduler priority", true);
                    AddTimerTool(grid, statusLabel, "0.500ms Kernel Timer", "Reduces command response time", "0.500ms precision timer active");
                    break;

                case "bloodborne":
                    AddTimerTool(grid, statusLabel, "0.500ms Multimedia Timer", "Locks 0.500ms kernel timer for parry & dodge pacing", "Kernel timer locked to 0.500ms precision");
                    AddPriorityTool(grid, statusLabel, profile, "Elevate bb-probe Process Priority", "Elevates bb-probe.exe thread priority for stable 60 FPS");
                    AddGpuTool(grid, statusLabel, profile, @"C:\Games\Bloodborne\bbport-windows\Bloodborne.exe");
                    break;

                case "ac4bf":
                    AddTimerTool(grid, statusLabel, "0.500ms Multimedia Timer", "Locks 0.500ms kernel timer for smooth frame pacing", "Kernel timer locked to 0.500ms precision");
                    AddPriorityTool(grid, statusLabel, profile, "High Process Priority (AC4BFSP)", "Elevates AC4BFSP.exe thread priority");
                    AddGpuTool(grid, statusLabel, profile, @"C:\Games\Assassins's Creed 4 - Black Flag\AC4BFSP.exe");
                    break;

                case "magicchess":
                    AddTimerTool(grid, statusLabel, "0.500ms Multimedia Timer", "Locks 0.500ms multimedia timer", "0.500ms precision timer active");
                    AddPriorityTool(grid, statusLabel, profile, "Unity Engine Scheduling Priority", "Elevates MagicChessGoGo.exe thread priority");
                    AddMemoryTrimTool(grid, statusLabel, "Trim Inactive Memory", "Flushes standby memory pages", true);
                    break;

                case "minecraft":
                    AddMemoryTrimTool(grid, statusLabel, "Java Working Set Memory Trim", "Cleans background memory pages", true);
                    AddPriorityTool(grid, statusLabel, profile, "High Process Scheduling Priority", "Elevates javaw.exe thread priority");
                    break;

                case "wuwa":
                    grid.Children.Add(CreateToolButton("Zero-Drawback WuWa UE4 & GPU Suite", () => { string m; _monitorService.GameTuner.ApplyWuWaZeroDrawbackSuite(out m); statusLabel.Text = m; Log(m); }, true, "ACE-safe UE4 anti-stutter Engine.ini, High-Perf GPU, and DirectFlip FSO bypass", () => _monitorService.GameTuner.IsWuWaZeroDrawbackSuiteActive(), () => { string m; _monitorService.GameTuner.RestoreWuWaZeroDrawbackSuite(out m); statusLabel.Text = m; Log(m); }));
                    grid.Children.Add(CreateToolButton("UE4 Anti-Stutter Shader & Streaming (Engine.ini)", () => { string m; _monitorService.GameTuner.ApplyWuWaEngineIniTuning(out m); statusLabel.Text = m; Log(m); }, true, "Reversible UE4 shader pipeline & async streaming CVars", () => _monitorService.GameTuner.IsWuWaEngineIniTuned(), () => { string m; _monitorService.GameTuner.RestoreWuWaEngineIniTuning(out m); statusLabel.Text = m; Log(m); }));
                    grid.Children.Add(CreateToolButton("Force High-Performance GPU (DX12)", () => { string m; _monitorService.GameTuner.EnforceDiscreteGpuForWuWa(out m); statusLabel.Text = m; Log(m); }, true, "High Performance discrete GPU routing for Client-Win64-Shipping.exe", () => _monitorService.GameTuner.IsWuWaGpuPreferenceActive()));
                    grid.Children.Add(CreateToolButton("Disable Fullscreen Optimizations", () => { string m; _monitorService.GameTuner.DisableWuWaFullscreenOptimizations(out m); statusLabel.Text = m; Log(m); }, true, "Disables Windows Fullscreen Optimizations & enables High-DPI awareness", () => _monitorService.GameTuner.IsWuWaFullscreenOptDisabled()));
                    break;

                default:
                    AddPriorityTool(grid, statusLabel, profile, "Pre-Arm 0.500ms Timer & Priority", "Arms 0.500ms timer and elevates process priority");
                    AddMemoryTrimTool(grid, statusLabel, "Trim Inactive Memory", "Frees idle standby memory pages");
                    break;
            }

            content.Children.Add(grid);
            panel.Child = content;
            return panel;
        }
    }
}
