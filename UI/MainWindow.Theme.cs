using System;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        internal static readonly CubicEase SharedEaseOut = CreateFrozenEase(EasingMode.EaseOut);
        internal static readonly CubicEase SharedEaseIn = CreateFrozenEase(EasingMode.EaseIn);

        private static CubicEase CreateFrozenEase(EasingMode mode)
        {
            var e = new CubicEase { EasingMode = mode };
            if (e.CanFreeze) e.Freeze();
            return e;
        }

        private static SolidColorBrush B(byte r, byte g, byte b, byte a = 255)
        {
            var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            if (br.CanFreeze) br.Freeze();
            return br;
        }

        private sealed class ThemePalette
        {
            public SolidColorBrush BgBase, BgSidebar, BgCard, BgCardHover, BgSunken, BgPill;
            public SolidColorBrush TextPrimary, TextSecondary, TextMuted, BadgeBg, BorderSubtle, BorderCard, BorderStrong;
            public SolidColorBrush AccentAction, AccentActionFg, AccentActionHover, ActiveStateBg;
            public SolidColorBrush ToolsPanelBg, ActiveBtnBg, NotificationBg, NotificationBorder, CalloutBg, AccordionBg, AccordionHover, SearchBg;
        }

        private static readonly ThemePalette DarkPalette = new ThemePalette
        {
            BgBase = B(11, 14, 20), BgSidebar = B(14, 18, 27), BgCard = B(18, 23, 34), BgCardHover = B(24, 31, 46), BgSunken = B(9, 12, 18), BgPill = B(26, 34, 51),
            TextPrimary = B(226, 232, 240), TextSecondary = B(148, 163, 184), TextMuted = B(100, 116, 139), BadgeBg = B(26, 34, 51),
            BorderSubtle = B(25, 32, 48), BorderCard = B(30, 37, 54), BorderStrong = B(45, 56, 79),
            AccentAction = B(226, 232, 240), AccentActionFg = B(11, 14, 20), AccentActionHover = B(255, 255, 255), ActiveStateBg = B(22, 42, 39),
            ToolsPanelBg = B(9, 12, 18), ActiveBtnBg = B(16, 185, 129, 26), NotificationBg = B(24, 31, 46), NotificationBorder = B(45, 56, 79),
            CalloutBg = B(14, 18, 27), AccordionBg = B(18, 23, 34), AccordionHover = B(24, 31, 46), SearchBg = B(9, 12, 18)
        };

        private static readonly ThemePalette LightPalette = new ThemePalette
        {
            BgBase = B(248, 250, 252), BgSidebar = B(241, 245, 249), BgCard = B(255, 255, 255), BgCardHover = B(241, 245, 249), BgSunken = B(226, 232, 240), BgPill = B(226, 232, 240),
            TextPrimary = B(15, 23, 42), TextSecondary = B(71, 85, 105), TextMuted = B(100, 116, 139), BadgeBg = B(226, 232, 240),
            BorderSubtle = B(226, 232, 240), BorderCard = B(203, 213, 225), BorderStrong = B(148, 163, 184),
            AccentAction = B(15, 23, 42), AccentActionFg = B(255, 255, 255), AccentActionHover = B(30, 41, 59), ActiveStateBg = B(209, 250, 229),
            ToolsPanelBg = B(241, 245, 249), ActiveBtnBg = B(16, 185, 129, 24), NotificationBg = B(255, 255, 255), NotificationBorder = B(203, 213, 225),
            CalloutBg = B(241, 245, 249), AccordionBg = B(241, 245, 249), AccordionHover = B(226, 232, 240), SearchBg = B(248, 250, 252)
        };

        private static class FrozenTheme
        {
            public static SolidColorBrush Freeze(SolidColorBrush b) { if (b.CanFreeze) b.Freeze(); return b; }

            public static readonly SolidColorBrush EmeraldBrush = B(16, 185, 129);
            public static readonly SolidColorBrush EmeraldBgBrush = B(16, 185, 129, 26);
            public static readonly SolidColorBrush EmeraldBorderBrush = B(16, 185, 129, 90);
            public static readonly SolidColorBrush BlueBrush = B(59, 130, 246);
            public static readonly SolidColorBrush BlueBgBrush = B(59, 130, 246, 26);
            public static readonly SolidColorBrush BlueBorderBrush = B(59, 130, 246, 90);
            public static readonly SolidColorBrush AmberBrush = B(245, 158, 11);
            public static readonly SolidColorBrush CrimsonBrush = B(239, 68, 68);
            public static readonly SolidColorBrush ActiveBtnBorder = EmeraldBrush;
            public static readonly SolidColorBrush StatusDotActive = EmeraldBrush;

            private static ThemePalette _p = DarkPalette;
            public static SolidColorBrush TextPrimary { get { return _p.TextPrimary; } }
            public static SolidColorBrush TextSecondary { get { return _p.TextSecondary; } }
            public static SolidColorBrush TextMuted { get { return _p.TextMuted; } }
            public static SolidColorBrush BadgeBg { get { return _p.BadgeBg; } }
            public static SolidColorBrush BorderSubtle { get { return _p.BorderSubtle; } }
            public static SolidColorBrush BorderCard { get { return _p.BorderCard; } }
            public static SolidColorBrush BorderStrong { get { return _p.BorderStrong; } }
            public static SolidColorBrush ToolsPanelBg { get { return _p.ToolsPanelBg; } }
            public static SolidColorBrush CardBg { get { return _p.BgCard; } }
            public static SolidColorBrush ActiveBtnBg { get { return _p.ActiveBtnBg; } }
            public static SolidColorBrush ActiveBtnFg { get { return _p.TextPrimary; } }
            public static SolidColorBrush NotificationBg { get { return _p.NotificationBg; } }
            public static SolidColorBrush NotificationBorder { get { return _p.NotificationBorder; } }
            public static SolidColorBrush CalloutBg { get { return _p.CalloutBg; } }
            public static SolidColorBrush StatusBadgeActiveBg { get { return _p.BadgeBg; } }
            public static SolidColorBrush AccordionHeaderBg { get { return _p.AccordionBg; } }
            public static SolidColorBrush AccordionHeaderHover { get { return _p.AccordionHover; } }
            public static SolidColorBrush SearchBoxBg { get { return _p.SearchBg; } }

            public static void SetMode(bool isDark) { _p = isDark ? DarkPalette : LightPalette; }
        }

        private void UpdateLatencyReductionBadge()
        {
            try
            {
                if (BadgeLatencySaved == null || TxtLatencySaved == null) return;
                int active = 0;
                var sb = new StringBuilder("Active Kernel & Hardware Subsystems:\r\n");

                double timerMs = (_monitorService != null && _monitorService.TimerEngine != null) ? _monitorService.TimerEngine.GetCurrentResolutionMs() : 1.0;
                bool timerActive = (_monitorService != null && _monitorService.TimerEngine != null && _monitorService.TimerEngine.IsHighResolutionActive) || (ChkTweakTimer != null && ChkTweakTimer.IsChecked == true);
                if (timerActive) { active++; sb.AppendFormat("- Kernel Timer: ACTIVE ({0:0.000} ms)\r\n", timerMs); }
                else sb.AppendFormat("- Kernel Timer: {0:0.000} ms (Default)\r\n", timerMs);

                bool directFlip = false, rawMouse = false;
                foreach (var kvp in _toolActiveStates)
                {
                    if (!kvp.Value) continue;
                    if (!directFlip && (kvp.Key.Contains("DirectFlip") || kvp.Key.Contains("Fullscreen") || kvp.Key.Contains("Borderless"))) directFlip = true;
                    if (!rawMouse && (kvp.Key.Contains("Mouse") || kvp.Key.Contains("Pointer") || kvp.Key.Contains("Raw"))) rawMouse = true;
                }
                if (directFlip) { active++; sb.AppendLine("- DWM DirectFlip Presentation: ENGAGED"); }
                if (ChkAudioStabilization != null && ChkAudioStabilization.IsChecked == true) { active++; sb.AppendLine("- AudioDG Multimedia Shield: ACTIVE"); }
                if (ChkPowerPlan != null && ChkPowerPlan.IsChecked == true) { active++; sb.AppendLine("- High Performance Power Switching: ARMED"); }
                if (rawMouse) { active++; sb.AppendLine("- 1:1 Raw Mouse Pacing: ACTIVE"); }
                if (_monitorService != null && _monitorService.NetworkService != null && _monitorService.NetworkService.IsOptimized()) { active++; sb.AppendLine("- Network TCPNoDelay: ACTIVE"); }

                TxtLatencySaved.Text = active > 0 ? (timerActive ? string.Format("{0:0.000} ms · {1} Active", timerMs, active) : string.Format("{0} Active", active)) : "Standard State";
                BadgeLatencySaved.ToolTip = sb.ToString().TrimEnd();
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
        }

        private void ThemeAccent_Click(object sender, MouseButtonEventArgs e)
        {
            var border = sender as Border;
            if (border != null && border.Tag != null) SwitchThemeAccent(border.Tag.ToString());
        }

        public void SwitchThemeAccent(string themeName) { SetThemeMode(themeName.Equals("dark", StringComparison.OrdinalIgnoreCase), true); }
        private void BtnThemeToggle_Click(object sender, RoutedEventArgs e) { SetThemeMode(!_isDarkMode, true); }

        public void SetThemeMode(bool isDark, bool showToast = true)
        {
            _isDarkMode = isDark;
            FrozenTheme.SetMode(isDark);
            if (_monitorService != null && _monitorService.Settings != null) { _monitorService.Settings.Theme = isDark ? "Dark" : "Light"; _monitorService.Settings.Save(); }

            ThemePalette p = isDark ? DarkPalette : LightPalette;
            Resources["BgBase"] = p.BgBase; Resources["BgSidebar"] = p.BgSidebar; Resources["BgCard"] = p.BgCard;
            Resources["BgCardHover"] = p.BgCardHover; Resources["BgSunken"] = p.BgSunken; Resources["BgPill"] = p.BgPill;
            Resources["BorderSubtle"] = p.BorderSubtle; Resources["BorderCard"] = p.BorderCard; Resources["BorderStrong"] = p.BorderStrong;
            Resources["TextPrimary"] = p.TextPrimary; Resources["TextSecondary"] = p.TextSecondary; Resources["TextMuted"] = p.TextMuted;
            Resources["AccentAction"] = p.AccentAction; Resources["AccentActionFg"] = p.AccentActionFg; Resources["AccentActionHover"] = p.AccentActionHover;
            Resources["ActiveStateBg"] = p.ActiveStateBg; Resources["ActiveStateBorder"] = FrozenTheme.EmeraldBrush; Resources["ActiveStateText"] = p.TextPrimary;

            if (IconSun != null) IconSun.Visibility = isDark ? Visibility.Collapsed : Visibility.Visible;
            if (IconMoon != null) IconMoon.Visibility = isDark ? Visibility.Visible : Visibility.Collapsed;
            if (BtnThemeToggle != null) BtnThemeToggle.ToolTip = isDark ? "Switch to Light Mode" : "Switch to Obsidian Dark Mode";
            if (showToast) ShowNotificationBanner(isDark ? "Obsidian Dark Mode" : "Light Mode");

            try
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero) UpdateDwmDarkMode(hwnd, isDark);
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }

            InvalidateActionVisualCache();
            SyncActionButtonVisuals();
            PopulateGameProfiles();
        }
    }
}
