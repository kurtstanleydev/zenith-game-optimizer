using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private static class FrozenTheme
        {
            public static SolidColorBrush Freeze(SolidColorBrush b) { if (b.CanFreeze) b.Freeze(); return b; }

            public static readonly SolidColorBrush EmeraldBrush = Freeze(new SolidColorBrush(Color.FromRgb(16, 185, 129)));
            public static readonly SolidColorBrush EmeraldBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(26, 16, 185, 129)));
            public static readonly SolidColorBrush EmeraldBorderBrush = Freeze(new SolidColorBrush(Color.FromArgb(90, 16, 185, 129)));

            public static readonly SolidColorBrush BlueBrush = Freeze(new SolidColorBrush(Color.FromRgb(59, 130, 246)));
            public static readonly SolidColorBrush BlueBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(26, 59, 130, 246)));
            public static readonly SolidColorBrush BlueBorderBrush = Freeze(new SolidColorBrush(Color.FromArgb(90, 59, 130, 246)));

            public static readonly SolidColorBrush AmberBrush = Freeze(new SolidColorBrush(Color.FromRgb(245, 158, 11)));
            public static readonly SolidColorBrush CrimsonBrush = Freeze(new SolidColorBrush(Color.FromRgb(239, 68, 68)));

            public static SolidColorBrush TextPrimary { get; private set; }
            public static SolidColorBrush TextSecondary { get; private set; }
            public static SolidColorBrush TextMuted { get; private set; }
            public static SolidColorBrush BadgeBg { get; private set; }
            public static SolidColorBrush BorderSubtle { get; private set; }
            public static SolidColorBrush BorderCard { get; private set; }
            public static SolidColorBrush BorderStrong { get; private set; }

            public static SolidColorBrush ToolsPanelBg { get; private set; }
            public static SolidColorBrush CardBg { get; private set; }
            public static SolidColorBrush ActiveBtnBg { get; private set; }
            public static SolidColorBrush ActiveBtnBorder { get; private set; }
            public static SolidColorBrush ActiveBtnFg { get; private set; }

            public static SolidColorBrush NotificationBg { get; private set; }
            public static SolidColorBrush NotificationBorder { get; private set; }
            public static SolidColorBrush CalloutBg { get; private set; }

            public static SolidColorBrush StatusBadgeActiveBg { get; private set; }
            public static SolidColorBrush StatusDotActive { get; private set; }

            public static SolidColorBrush AccordionHeaderBg { get; private set; }
            public static SolidColorBrush AccordionHeaderHover { get; private set; }
            public static SolidColorBrush SearchBoxBg { get; private set; }

            static FrozenTheme()
            {
                SetMode(true); // Default Obsidian Dark Mode
            }

            public static void SetMode(bool isDark)
            {
                if (isDark)
                {
                    TextPrimary = Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));
                    TextSecondary = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));
                    TextMuted = Freeze(new SolidColorBrush(Color.FromRgb(100, 116, 139)));
                    BadgeBg = Freeze(new SolidColorBrush(Color.FromRgb(26, 34, 51)));
                    BorderSubtle = Freeze(new SolidColorBrush(Color.FromRgb(25, 32, 48)));
                    BorderCard = Freeze(new SolidColorBrush(Color.FromRgb(30, 37, 54)));
                    BorderStrong = Freeze(new SolidColorBrush(Color.FromRgb(45, 56, 79)));

                    ToolsPanelBg = Freeze(new SolidColorBrush(Color.FromRgb(9, 12, 18)));
                    CardBg = Freeze(new SolidColorBrush(Color.FromRgb(18, 23, 34)));
                    ActiveBtnBg = Freeze(new SolidColorBrush(Color.FromArgb(26, 16, 185, 129)));
                    ActiveBtnBorder = EmeraldBrush;
                    ActiveBtnFg = Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));

                    NotificationBg = Freeze(new SolidColorBrush(Color.FromRgb(24, 31, 46)));
                    NotificationBorder = Freeze(new SolidColorBrush(Color.FromRgb(45, 56, 79)));
                    CalloutBg = Freeze(new SolidColorBrush(Color.FromRgb(14, 18, 27)));

                    StatusBadgeActiveBg = Freeze(new SolidColorBrush(Color.FromRgb(26, 34, 51)));
                    StatusDotActive = EmeraldBrush;

                    AccordionHeaderBg = Freeze(new SolidColorBrush(Color.FromRgb(18, 23, 34)));
                    AccordionHeaderHover = Freeze(new SolidColorBrush(Color.FromRgb(24, 31, 46)));
                    SearchBoxBg = Freeze(new SolidColorBrush(Color.FromRgb(9, 12, 18)));
                }
                else
                {
                    TextPrimary = Freeze(new SolidColorBrush(Color.FromRgb(15, 23, 42)));
                    TextSecondary = Freeze(new SolidColorBrush(Color.FromRgb(71, 85, 105)));
                    TextMuted = Freeze(new SolidColorBrush(Color.FromRgb(100, 116, 139)));
                    BadgeBg = Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));
                    BorderSubtle = Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));
                    BorderCard = Freeze(new SolidColorBrush(Color.FromRgb(203, 213, 225)));
                    BorderStrong = Freeze(new SolidColorBrush(Color.FromRgb(148, 163, 184)));

                    ToolsPanelBg = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
                    CardBg = Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));
                    ActiveBtnBg = Freeze(new SolidColorBrush(Color.FromArgb(24, 16, 185, 129)));
                    ActiveBtnBorder = EmeraldBrush;
                    ActiveBtnFg = Freeze(new SolidColorBrush(Color.FromRgb(15, 23, 42)));

                    NotificationBg = Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));
                    NotificationBorder = Freeze(new SolidColorBrush(Color.FromRgb(203, 213, 225)));
                    CalloutBg = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));

                    StatusBadgeActiveBg = Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));
                    StatusDotActive = EmeraldBrush;

                    AccordionHeaderBg = Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
                    AccordionHeaderHover = Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));
                    SearchBoxBg = Freeze(new SolidColorBrush(Color.FromRgb(248, 250, 252)));
                }
            }
        }

        private void UpdateLatencyReductionBadge()
        {
            try
            {
                if (BadgeLatencySaved == null || TxtLatencySaved == null) return;

                int activeSubsystems = 0;
                var breakdown = new System.Text.StringBuilder();
                breakdown.AppendLine("Active Kernel & Hardware Subsystems:");

                double currentTimerMs = _monitorService != null && _monitorService.TimerEngine != null
                    ? _monitorService.TimerEngine.GetCurrentResolutionMs()
                    : 1.0;
                bool timerActive = (_monitorService != null && _monitorService.TimerEngine != null && _monitorService.TimerEngine.IsHighResolutionActive)
                                   || (ChkTweakTimer != null && ChkTweakTimer.IsChecked == true);
                if (timerActive)
                {
                    activeSubsystems++;
                    breakdown.AppendLine(string.Format("- Kernel Timer: ACTIVE ({0:0.000} ms)", currentTimerMs));
                }
                else
                {
                    breakdown.AppendLine(string.Format("- Kernel Timer: {0:0.000} ms (Default)", currentTimerMs));
                }

                bool directFlipActive = false;
                foreach (var kvp in _toolActiveStates)
                {
                    if (kvp.Value && (kvp.Key.Contains("DirectFlip") || kvp.Key.Contains("Fullscreen") || kvp.Key.Contains("Borderless")))
                    {
                        directFlipActive = true;
                        break;
                    }
                }
                if (directFlipActive)
                {
                    activeSubsystems++;
                    breakdown.AppendLine("- DWM DirectFlip Presentation: ENGAGED");
                }

                if (ChkAudioStabilization != null && ChkAudioStabilization.IsChecked == true)
                {
                    activeSubsystems++;
                    breakdown.AppendLine("- AudioDG Multimedia Shield: ACTIVE");
                }

                if (ChkPowerPlan != null && ChkPowerPlan.IsChecked == true)
                {
                    activeSubsystems++;
                    breakdown.AppendLine("- High Performance Power Switching: ARMED");
                }

                bool rawMouseActive = false;
                foreach (var kvp in _toolActiveStates)
                {
                    if (kvp.Value && (kvp.Key.Contains("Mouse") || kvp.Key.Contains("Pointer") || kvp.Key.Contains("Raw")))
                    {
                        rawMouseActive = true;
                        break;
                    }
                }
                if (rawMouseActive)
                {
                    activeSubsystems++;
                    breakdown.AppendLine("- 1:1 Raw Mouse Pacing: ACTIVE");
                }

                if (_monitorService != null && _monitorService.NetworkService != null && _monitorService.NetworkService.IsOptimized())
                {
                    activeSubsystems++;
                    breakdown.AppendLine("- Network TCPNoDelay: ACTIVE");
                }

                if (activeSubsystems > 0)
                {
                    TxtLatencySaved.Text = timerActive
                        ? string.Format("{0:0.000} ms · {1} Active", currentTimerMs, activeSubsystems)
                        : string.Format("{0} Active", activeSubsystems);
                }
                else
                {
                    TxtLatencySaved.Text = "Standard State";
                }

                BadgeLatencySaved.ToolTip = breakdown.ToString().TrimEnd();
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
        }

        private void ThemeAccent_Click(object sender, MouseButtonEventArgs e)
        {
            var border = sender as Border;
            if (border != null && border.Tag != null)
            {
                SwitchThemeAccent(border.Tag.ToString());
            }
        }

        public void SwitchThemeAccent(string themeName)
        {
            SetThemeMode(themeName.Equals("dark", StringComparison.OrdinalIgnoreCase), true);
        }

        private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
        {
            SetThemeMode(!_isDarkMode, true);
        }

        public void SetThemeMode(bool isDark, bool showToast = true)
        {
            _isDarkMode = isDark;
            FrozenTheme.SetMode(isDark);
            if (_monitorService != null && _monitorService.Settings != null)
            {
                _monitorService.Settings.Theme = isDark ? "Dark" : "Light";
                _monitorService.Settings.Save();
            }

            if (isDark)
            {
                Resources["BgBase"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(11, 14, 20)));
                Resources["BgSidebar"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(14, 18, 27)));
                Resources["BgCard"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(18, 23, 34)));
                Resources["BgCardHover"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(24, 31, 46)));
                Resources["BgSunken"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(9, 12, 18)));
                Resources["BgPill"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(26, 34, 51)));

                Resources["BorderSubtle"] = FrozenTheme.BorderSubtle;
                Resources["BorderCard"] = FrozenTheme.BorderCard;
                Resources["BorderStrong"] = FrozenTheme.BorderStrong;

                Resources["TextPrimary"] = FrozenTheme.TextPrimary;
                Resources["TextSecondary"] = FrozenTheme.TextSecondary;
                Resources["TextMuted"] = FrozenTheme.TextMuted;

                Resources["AccentAction"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));
                Resources["AccentActionFg"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(11, 14, 20)));
                Resources["AccentActionHover"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));

                Resources["ActiveStateBg"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(22, 42, 39)));
                Resources["ActiveStateBorder"] = FrozenTheme.EmeraldBrush;
                Resources["ActiveStateText"] = FrozenTheme.TextPrimary;

                if (IconSun != null) IconSun.Visibility = Visibility.Collapsed;
                if (IconMoon != null) IconMoon.Visibility = Visibility.Visible;
                if (BtnThemeToggle != null) BtnThemeToggle.ToolTip = "Switch to Light Mode";
                if (showToast) ShowNotificationBanner("Obsidian Dark Mode");
            }
            else
            {
                Resources["BgBase"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(248, 250, 252)));
                Resources["BgSidebar"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
                Resources["BgCard"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));
                Resources["BgCardHover"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(241, 245, 249)));
                Resources["BgSunken"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));
                Resources["BgPill"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(226, 232, 240)));

                Resources["BorderSubtle"] = FrozenTheme.BorderSubtle;
                Resources["BorderCard"] = FrozenTheme.BorderCard;
                Resources["BorderStrong"] = FrozenTheme.BorderStrong;

                Resources["TextPrimary"] = FrozenTheme.TextPrimary;
                Resources["TextSecondary"] = FrozenTheme.TextSecondary;
                Resources["TextMuted"] = FrozenTheme.TextMuted;

                Resources["AccentAction"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(15, 23, 42)));
                Resources["AccentActionFg"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(255, 255, 255)));
                Resources["AccentActionHover"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(30, 41, 59)));

                Resources["ActiveStateBg"] = FrozenTheme.Freeze(new SolidColorBrush(Color.FromRgb(209, 250, 229)));
                Resources["ActiveStateBorder"] = FrozenTheme.EmeraldBrush;
                Resources["ActiveStateText"] = FrozenTheme.TextPrimary;

                if (IconSun != null) IconSun.Visibility = Visibility.Visible;
                if (IconMoon != null) IconMoon.Visibility = Visibility.Collapsed;
                if (BtnThemeToggle != null) BtnThemeToggle.ToolTip = "Switch to Obsidian Dark Mode";
                if (showToast) ShowNotificationBanner("Light Mode");
            }

            try
            {
                IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    UpdateDwmDarkMode(hwnd, isDark);
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }

            InvalidateActionVisualCache();
            SyncActionButtonVisuals();
            PopulateGameProfiles();
        }
    }
}
