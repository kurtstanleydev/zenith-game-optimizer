using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private bool? _lastSyncedBoostActive, _lastSyncedCoolingActive;
        private string _lastSyncedViewMode;
        private Style _cachedSecondaryBtnStyle, _cachedAccentBtnStyle;
        private bool _isUpdatingSortVisuals;

        private static readonly Regex ActiveToolsArrayRegex = new Regex(@"\""ActiveTools\""\s*:\s*\[([^\]]*)\]", RegexOptions.Compiled);
        private static readonly Regex QuotedStringRegex = new Regex(@"\""([^\""]+)\""", RegexOptions.Compiled);

        private void BtnBenchmarkPing_Click(object sender, RoutedEventArgs e)
        {
            string host = "1.1.1.1";
            var item = CmbPingTarget != null ? CmbPingTarget.SelectedItem as ComboBoxItem : null;
            if (item != null && item.Tag != null) host = item.Tag.ToString();

            if (TxtPingResult != null) TxtPingResult.Text = "Sending multi-sample packet bursts to " + host + "...";
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                long avg, jitter; int loss;
                string res = _monitorService.NetworkService.BenchmarkConnection(host, out avg, out jitter, out loss);
                Dispatcher.Invoke(new Action(delegate { if (TxtPingResult != null) TxtPingResult.Text = res; Log("Latency Benchmark (" + host + "): " + res); }));
            });
        }

        internal void InvalidateActionVisualCache()
        {
            _lastSyncedBoostActive = _lastSyncedCoolingActive = null;
            _lastSyncedViewMode = _lastProfilesRenderSignature = null;
        }

        internal void SyncActionButtonVisuals()
        {
            if (_monitorService == null) return;
            bool boostActive = _monitorService.IsManualBoostActive;
            if (BtnManualBoost != null && (!_lastSyncedBoostActive.HasValue || _lastSyncedBoostActive.Value != boostActive))
            {
                _lastSyncedBoostActive = boostActive;
                if (boostActive)
                {
                    if (_cachedSecondaryBtnStyle == null) _cachedSecondaryBtnStyle = (Style)FindResource("SecondaryBtn");
                    BtnManualBoost.Content = "Boosted"; BtnManualBoost.Style = _cachedSecondaryBtnStyle;
                    BtnManualBoost.Background = FrozenTheme.EmeraldBgBrush; BtnManualBoost.BorderBrush = FrozenTheme.EmeraldBrush; BtnManualBoost.Foreground = FrozenTheme.EmeraldBrush;
                }
                else
                {
                    if (_cachedAccentBtnStyle == null) _cachedAccentBtnStyle = (Style)FindResource("AccentBtn");
                    BtnManualBoost.Content = "Boost System"; BtnManualBoost.Style = _cachedAccentBtnStyle;
                    BtnManualBoost.ClearValue(Button.BackgroundProperty); BtnManualBoost.ClearValue(Button.BorderBrushProperty); BtnManualBoost.ClearValue(Button.ForegroundProperty);
                }
            }

            bool coolingActive = _monitorService.PowerService.IsInstantCooldownActive();
            if (!_lastSyncedCoolingActive.HasValue || _lastSyncedCoolingActive.Value != coolingActive)
            {
                _lastSyncedCoolingActive = coolingActive;
                ApplyCooldownButtonStyle(BtnCooldownNow, coolingActive, "Cooling", "Cooldown");
                ApplyCooldownButtonStyle(BtnCooldownView, coolingActive, "Cooling", "Rapid Cooldown");
            }
        }

        private void ApplyCooldownButtonStyle(Button btn, bool active, string activeText, string idleText)
        {
            if (btn == null) return;
            btn.Content = active ? activeText : idleText;
            if (active) { btn.Background = FrozenTheme.BlueBgBrush; btn.BorderBrush = FrozenTheme.BlueBrush; btn.Foreground = FrozenTheme.BlueBrush; }
            else { btn.ClearValue(Button.BackgroundProperty); btn.ClearValue(Button.BorderBrushProperty); btn.ClearValue(Button.ForegroundProperty); }
        }

        internal void ResetActionButtonsAndToolVisuals()
        {
            _toolActiveStates.Clear(); SaveToolStates();
            InvalidateActionVisualCache(); SyncActionButtonVisuals(); PopulateGameProfiles(); UpdateLatencyReductionBadge();
        }

        private void SetThermalGuardToggleVisual(bool enabled)
        {
            bool prev = _isLoadingSettings; _isLoadingSettings = true;
            try { if (ChkLaptopCooler != null) ChkLaptopCooler.IsChecked = enabled; if (_trayCoolerMenuItem != null) _trayCoolerMenuItem.Checked = enabled; }
            finally { _isLoadingSettings = prev; }
        }

        private void ResetHeroToIdle()
        {
            if (DashHeroTitle != null) DashHeroTitle.Text = "Game Library";
            if (DashHeroDesc != null) DashHeroDesc.Text = (_monitorService.Settings != null && _monitorService.Settings.AutoOptimizeOnGameLaunch) ? "Auto-boost active on game launch" : "Manual boost mode";
        }

        private void BtnManualBoost_Click(object sender, RoutedEventArgs e)
        {
            if (_monitorService.IsManualBoostActive)
            {
                string msg; _monitorService.DisengageManualBoost(out msg);
                SyncActionButtonVisuals(); UpdateLatencyReductionBadge(); ResetHeroToIdle();
                Log(msg); ShowNotificationBanner("Manual Boost disengaged", "info"); UpdateEnginePulseBadge("Ready", Color.FromRgb(16, 185, 129));
                return;
            }
            if (_monitorService.PowerService.IsInstantCooldownActive())
            {
                string cm; _monitorService.PowerService.RestoreLaptopThermalGuard(out cm);
                _monitorService.Settings.EnableLaptopThermalGuard = false; _monitorService.Settings.Save(); SetThermalGuardToggleVisual(false);
            }

            long freed; string statusMsg;
            _monitorService.EngageManualBoost(out freed, out statusMsg);
            double mb = Math.Round((double)freed / (1024 * 1024), 1);
            SyncActionButtonVisuals(); UpdateLatencyReductionBadge();
            if (DashHeroTitle != null) DashHeroTitle.Text = "High-Performance Gaming Mode Active";
            if (DashHeroDesc != null) DashHeroDesc.Text = "0.500 ms timer, audio shield, and High Performance power scheme active.";
            Log(statusMsg);
            ShowNotificationBanner("System Boost Active (" + (mb > 0 ? ("Freed " + mb.ToString("0.0") + " MB RAM") : "Memory Optimal") + ")", "boost");
            UpdateEnginePulseBadge("Boosted", Color.FromRgb(16, 185, 129));
        }

        private void BtnInstantCooldown_Click(object sender, RoutedEventArgs e)
        {
            if (_monitorService.PowerService.IsInstantCooldownActive())
            {
                string rm; _monitorService.PowerService.RestoreLaptopThermalGuard(out rm);
                _monitorService.Settings.EnableLaptopThermalGuard = false; _monitorService.Settings.Save();
                SetThermalGuardToggleVisual(false); SyncActionButtonVisuals(); ResetHeroToIdle();
                Log(rm); ShowNotificationBanner("Cooldown disengaged · Standard thermals restored", "info"); UpdateEnginePulseBadge("Ready", Color.FromRgb(16, 185, 129));
                return;
            }
            if (_monitorService.IsManualBoostActive) { string dm; _monitorService.DisengageManualBoost(out dm); }

            string msg; _monitorService.PowerService.EngageInstantCooldown(out msg);
            double mb = Math.Round((double)_monitorService.MemoryService.PurgeSafeBackgroundMemory() / (1024 * 1024), 1);
            _monitorService.Settings.EnableLaptopThermalGuard = true; _monitorService.Settings.Save();
            SetThermalGuardToggleVisual(true); SyncActionButtonVisuals();
            if (DashHeroTitle != null) DashHeroTitle.Text = "Laptop Cooldown Mode Active";
            if (DashHeroDesc != null) DashHeroDesc.Text = "Active ACPI cooling engaged with 80% CPU ceiling to reduce temperatures.";
            Log(msg);
            ShowNotificationBanner("Laptop Cooldown Active (" + (mb > 0 ? ("Freed " + mb.ToString("0.0") + " MB RAM") : "Memory Optimal") + ")", "cooling");
            UpdateEnginePulseBadge("Cooling", Color.FromRgb(59, 130, 246));
            if (_notifyIcon != null) _notifyIcon.ShowBalloonTip(1500, "Zenith Laptop Cooldown", "Active fan cooling engaged with 80% CPU cap.", System.Windows.Forms.ToolTipIcon.Info);
        }

        private void BtnExportProfile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sfd = new Microsoft.Win32.SaveFileDialog
                {
                    Title = "Export Zenith Optimization Profile",
                    Filter = "Zenith Profile (*.zenith)|*.zenith|JSON File (*.json)|*.json",
                    FileName = string.Format("Zenith_Profile_{0}_{1:yyyyMMdd_HHmm}.zenith", _monitorService.ActiveProfile != null ? _monitorService.ActiveProfile.Id : "Global", DateTime.Now)
                };
                if (sfd.ShowDialog() != true) return;
                var sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine("  \"AppName\": \"Zenith Game Optimizer\",");
                sb.AppendFormat("  \"ExportDate\": \"{0:O}\",\r\n", DateTime.UtcNow);
                sb.AppendFormat("  \"ActiveProfile\": \"{0}\",\r\n", _monitorService.ActiveProfile != null ? _monitorService.ActiveProfile.Id : "None");
                sb.AppendLine("  \"ActiveTools\": [");
                var keys = new List<string>();
                foreach (var kvp in _toolActiveStates) if (kvp.Value) keys.Add(kvp.Key);
                for (int i = 0; i < keys.Count; i++) sb.AppendFormat("    \"{0}\"{1}\r\n", keys[i].Replace("\"", "\\\""), i < keys.Count - 1 ? "," : "");
                sb.AppendLine("  ]"); sb.AppendLine("}");
                File.WriteAllText(sfd.FileName, sb.ToString());
                ShowNotificationBanner("Profile exported to " + Path.GetFileName(sfd.FileName));
            }
            catch (Exception ex) { ShowNotificationBanner("Export Failed: " + ex.Message); }
        }

        private void BtnImportProfile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var ofd = new Microsoft.Win32.OpenFileDialog { Title = "Import Zenith Optimization Profile", Filter = "Zenith Profile (*.zenith;*.json)|*.zenith;*.json|All Files (*.*)|*.*" };
                if (ofd.ShowDialog() != true) return;
                int loaded = 0;
                var m = ActiveToolsArrayRegex.Match(File.ReadAllText(ofd.FileName));
                if (m.Success) foreach (Match item in QuotedStringRegex.Matches(m.Groups[1].Value)) { _toolActiveStates[item.Groups[1].Value] = true; loaded++; }
                SaveToolStates(); PopulateGameProfiles(); UpdateLatencyReductionBadge();
                ShowNotificationBanner(string.Format("Profile imported ({0} tools)", loaded));
            }
            catch (Exception ex) { ShowNotificationBanner("Import Failed: " + ex.Message); }
        }

        private void UpdateViewSwitcherVisuals(string viewMode)
        {
            if (BtnViewCards == null || BtnViewList == null || string.Equals(_lastSyncedViewMode, viewMode, StringComparison.Ordinal)) return;
            _lastSyncedViewMode = viewMode;
            bool cards = viewMode == "Cards";
            Brush activeBg = (Brush)FindResource("BgCard"), activeFg = (Brush)FindResource("TextPrimary"), muted = (Brush)FindResource("TextMuted");
            BtnViewCards.Background = cards ? activeBg : Brushes.Transparent; BtnViewCards.Foreground = cards ? activeFg : muted; BtnViewCards.FontWeight = cards ? FontWeights.SemiBold : FontWeights.Medium;
            BtnViewList.Background = !cards ? activeBg : Brushes.Transparent; BtnViewList.Foreground = !cards ? activeFg : muted; BtnViewList.FontWeight = !cards ? FontWeights.SemiBold : FontWeights.Medium;
        }

        private void UpdateSortComboVisuals(string sortMode)
        {
            if (CmbSortGames == null) return;
            _isUpdatingSortVisuals = true;
            try
            {
                foreach (ComboBoxItem item in CmbSortGames.Items)
                    if (item != null && item.Tag != null && item.Tag.ToString().Equals(sortMode, StringComparison.OrdinalIgnoreCase))
                    { if (CmbSortGames.SelectedItem != item) CmbSortGames.SelectedItem = item; break; }
            }
            finally { _isUpdatingSortVisuals = false; }
        }

        private void AnimateViewTransition()
        {
            if (PnlGameProfilesList == null) return;
            PnlGameProfilesList.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.25, 1.0, new Duration(TimeSpan.FromMilliseconds(180))) { EasingFunction = SharedEaseOut });
            var trans = PnlGameProfilesList.RenderTransform as TranslateTransform;
            if (trans == null || trans.IsFrozen) { trans = new TranslateTransform(0, 0); PnlGameProfilesList.RenderTransform = trans; }
            trans.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10.0, 0.0, new Duration(TimeSpan.FromMilliseconds(180))) { EasingFunction = SharedEaseOut });
        }

        private void SwitchGameView(string mode)
        {
            if (_monitorService == null || _monitorService.Settings == null || _monitorService.Settings.GameViewMode == mode) return;
            _monitorService.Settings.GameViewMode = mode; _monitorService.Settings.Save();
            PopulateGameProfiles(); AnimateViewTransition();
        }

        private void BtnViewCards_Click(object sender, RoutedEventArgs e) { SwitchGameView("Cards"); }
        private void BtnViewList_Click(object sender, RoutedEventArgs e) { SwitchGameView("Deck"); }

        private void CmbSortGames_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSortVisuals || _isLoadingSettings || _monitorService == null || _monitorService.Settings == null) return;
            var item = CmbSortGames.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag != null && _monitorService.Settings.GameSortMode != item.Tag.ToString())
            {
                _monitorService.Settings.GameSortMode = item.Tag.ToString();
                _monitorService.Settings.Save();
                PopulateGameProfiles();
            }
        }
    }
}
