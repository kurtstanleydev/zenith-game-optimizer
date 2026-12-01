using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private void BtnBenchmarkPing_Click(object sender, RoutedEventArgs e)
        {
            string host = "1.1.1.1";
            if (CmbPingTarget != null && CmbPingTarget.SelectedItem != null)
            {
                var item = CmbPingTarget.SelectedItem as ComboBoxItem;
                if (item != null && item.Tag != null)
                {
                    host = item.Tag.ToString();
                }
            }

            if (TxtPingResult != null) TxtPingResult.Text = "Sending multi-sample packet bursts to " + host + "...";
            System.Threading.ThreadPool.QueueUserWorkItem(delegate
            {
                long avgPing, jitter;
                int packetLoss;
                string result = _monitorService.NetworkService.BenchmarkConnection(host, out avgPing, out jitter, out packetLoss);
                Dispatcher.Invoke(new Action(delegate
                {
                    if (TxtPingResult != null) TxtPingResult.Text = result;
                    Log("Latency Benchmark (" + host + "): " + result);
                }));
            });
        }

        private bool? _lastSyncedBoostActive;
        private bool? _lastSyncedCoolingActive;
        private string _lastSyncedViewMode;
        private Style _cachedSecondaryBtnStyle;
        private Style _cachedAccentBtnStyle;

        internal void InvalidateActionVisualCache()
        {
            _lastSyncedBoostActive = null;
            _lastSyncedCoolingActive = null;
            _lastSyncedViewMode = null;
            _lastProfilesRenderSignature = null;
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
                    BtnManualBoost.Content = "Boosted";
                    BtnManualBoost.Style = _cachedSecondaryBtnStyle;
                    BtnManualBoost.Background = FrozenTheme.EmeraldBgBrush;
                    BtnManualBoost.BorderBrush = FrozenTheme.EmeraldBrush;
                    BtnManualBoost.Foreground = FrozenTheme.EmeraldBrush;
                }
                else
                {
                    if (_cachedAccentBtnStyle == null) _cachedAccentBtnStyle = (Style)FindResource("AccentBtn");
                    BtnManualBoost.Content = "Boost System";
                    BtnManualBoost.Style = _cachedAccentBtnStyle;
                    BtnManualBoost.ClearValue(Button.BackgroundProperty);
                    BtnManualBoost.ClearValue(Button.BorderBrushProperty);
                    BtnManualBoost.ClearValue(Button.ForegroundProperty);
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
            if (active)
            {
                btn.Background = FrozenTheme.BlueBgBrush;
                btn.BorderBrush = FrozenTheme.BlueBrush;
                btn.Foreground = FrozenTheme.BlueBrush;
            }
            else
            {
                btn.ClearValue(Button.BackgroundProperty);
                btn.ClearValue(Button.BorderBrushProperty);
                btn.ClearValue(Button.ForegroundProperty);
            }
        }

        internal void ResetActionButtonsAndToolVisuals()
        {
            _toolActiveStates.Clear();
            SaveToolStates();
            InvalidateActionVisualCache();
            SyncActionButtonVisuals();
            PopulateGameProfiles();
            UpdateLatencyReductionBadge();
        }

        private void SetThermalGuardToggleVisual(bool enabled)
        {
            bool prevLoading = _isLoadingSettings;
            _isLoadingSettings = true;
            try
            {
                if (ChkLaptopCooler != null) ChkLaptopCooler.IsChecked = enabled;
                if (_trayCoolerMenuItem != null) _trayCoolerMenuItem.Checked = enabled;
            }
            finally
            {
                _isLoadingSettings = prevLoading;
            }
        }

        private void BtnManualBoost_Click(object sender, RoutedEventArgs e)
        {
            if (_monitorService.IsManualBoostActive)
            {
                string disengageMsg;
                _monitorService.DisengageManualBoost(out disengageMsg);
                SyncActionButtonVisuals();
                UpdateLatencyReductionBadge();

                if (DashHeroTitle != null) DashHeroTitle.Text = "Game Library";
                if (DashHeroDesc != null)
                {
                    DashHeroDesc.Text = (_monitorService.Settings != null && _monitorService.Settings.AutoOptimizeOnGameLaunch)
                        ? "Auto-boost active on game launch"
                        : "Manual boost mode";
                }

                Log(disengageMsg);
                ShowNotificationBanner("Manual Boost disengaged", "info");
                UpdateEnginePulseBadge("Ready", Color.FromRgb(16, 185, 129));
                return;
            }

            if (_monitorService.PowerService.IsInstantCooldownActive())
            {
                string coolRestoreMsg;
                _monitorService.PowerService.RestoreLaptopThermalGuard(out coolRestoreMsg);
                _monitorService.Settings.EnableLaptopThermalGuard = false;
                _monitorService.Settings.Save();
                SetThermalGuardToggleVisual(false);
            }

            long freed;
            string statusMsg;
            _monitorService.EngageManualBoost(out freed, out statusMsg);
            double mb = Math.Round((double)freed / (1024 * 1024), 1);

            SyncActionButtonVisuals();
            UpdateLatencyReductionBadge();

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
                string restoreMsg;
                _monitorService.PowerService.RestoreLaptopThermalGuard(out restoreMsg);
                _monitorService.Settings.EnableLaptopThermalGuard = false;
                _monitorService.Settings.Save();
                SetThermalGuardToggleVisual(false);
                SyncActionButtonVisuals();

                if (DashHeroTitle != null) DashHeroTitle.Text = "Game Library";
                if (DashHeroDesc != null)
                {
                    DashHeroDesc.Text = (_monitorService.Settings != null && _monitorService.Settings.AutoOptimizeOnGameLaunch)
                        ? "Auto-boost active on game launch"
                        : "Manual boost mode";
                }

                Log(restoreMsg);
                ShowNotificationBanner("Cooldown disengaged · Standard thermals restored", "info");
                UpdateEnginePulseBadge("Ready", Color.FromRgb(16, 185, 129));
                return;
            }

            if (_monitorService.IsManualBoostActive)
            {
                string disengageMsg;
                _monitorService.DisengageManualBoost(out disengageMsg);
            }

            string msg;
            _monitorService.PowerService.EngageInstantCooldown(out msg);
            long freed = _monitorService.MemoryService.PurgeSafeBackgroundMemory();
            double mb = Math.Round((double)freed / (1024 * 1024), 1);

            _monitorService.Settings.EnableLaptopThermalGuard = true;
            _monitorService.Settings.Save();
            SetThermalGuardToggleVisual(true);
            SyncActionButtonVisuals();

            if (DashHeroTitle != null) DashHeroTitle.Text = "Laptop Cooldown Mode Active";
            if (DashHeroDesc != null) DashHeroDesc.Text = "Active ACPI cooling engaged with 80% CPU ceiling to reduce temperatures.";

            Log(msg);
            ShowNotificationBanner("Laptop Cooldown Active (" + (mb > 0 ? ("Freed " + mb.ToString("0.0") + " MB RAM") : "Memory Optimal") + ")", "cooling");
            UpdateEnginePulseBadge("Cooling", Color.FromRgb(59, 130, 246));

            if (_notifyIcon != null)
            {
                _notifyIcon.ShowBalloonTip(1500, "Zenith Laptop Cooldown",
                    "Active fan cooling engaged with 80% CPU cap.",
                    System.Windows.Forms.ToolTipIcon.Info);
            }
        }

        private void BtnExportProfile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sfd = new Microsoft.Win32.SaveFileDialog()
                {
                    Title = "Export Zenith Optimization Profile",
                    Filter = "Zenith Profile (*.zenith)|*.zenith|JSON File (*.json)|*.json",
                    FileName = string.Format("Zenith_Profile_{0}_{1:yyyyMMdd_HHmm}.zenith",
                        _monitorService.ActiveProfile != null ? _monitorService.ActiveProfile.Id : "Global",
                        DateTime.Now)
                };

                if (sfd.ShowDialog() == true)
                {
                    var sb = new System.Text.StringBuilder();
                    sb.AppendLine("{");
                    sb.AppendLine("  \"AppName\": \"Zenith Game Optimizer\",");
                    sb.AppendLine("  \"Version\": \"2.5\",");
                    sb.AppendLine(string.Format("  \"ExportDate\": \"{0:O}\",", DateTime.UtcNow));
                    sb.AppendLine(string.Format("  \"ActiveProfile\": \"{0}\",", _monitorService.ActiveProfile != null ? _monitorService.ActiveProfile.Id : "None"));
                    sb.AppendLine("  \"AutoOptimize\": " + (ChkAutoOptimize.IsChecked == true ? "true" : "false") + ",");
                    sb.AppendLine("  \"TweakTimer\": " + (ChkTweakTimer.IsChecked == true ? "true" : "false") + ",");
                    sb.AppendLine("  \"AudioStabilization\": " + (ChkAudioStabilization.IsChecked == true ? "true" : "false") + ",");
                    
                    sb.AppendLine("  \"ActiveTools\": [");
                    var activeKeys = new List<string>();
                    foreach (var kvp in _toolActiveStates)
                    {
                        if (kvp.Value) activeKeys.Add(kvp.Key);
                    }
                    for (int i = 0; i < activeKeys.Count; i++)
                    {
                        string comma = (i < activeKeys.Count - 1) ? "," : "";
                        sb.AppendLine(string.Format("    \"{0}\"{1}", activeKeys[i].Replace("\"", "\\\""), comma));
                    }
                    sb.AppendLine("  ]");
                    sb.AppendLine("}");

                    File.WriteAllText(sfd.FileName, sb.ToString());
                    ShowNotificationBanner("Profile exported successfully to " + Path.GetFileName(sfd.FileName));
                }
            }
            catch (Exception ex)
            {
                ShowNotificationBanner("Export Failed: " + ex.Message);
            }
        }

        private static readonly System.Text.RegularExpressions.Regex ActiveToolsArrayRegex =
            new System.Text.RegularExpressions.Regex(@"\""ActiveTools\""\s*:\s*\[([^\]]*)\]", System.Text.RegularExpressions.RegexOptions.Compiled);
        private static readonly System.Text.RegularExpressions.Regex QuotedStringRegex =
            new System.Text.RegularExpressions.Regex(@"\""([^\""]+)\""", System.Text.RegularExpressions.RegexOptions.Compiled);

        private void BtnImportProfile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var ofd = new Microsoft.Win32.OpenFileDialog()
                {
                    Title = "Import Zenith Optimization Profile",
                    Filter = "Zenith Profile (*.zenith;*.json)|*.zenith;*.json|All Files (*.*)|*.*"
                };

                if (ofd.ShowDialog() == true)
                {
                    string json = File.ReadAllText(ofd.FileName);
                    int loadedTools = 0;

                    var toolMatch = ActiveToolsArrayRegex.Match(json);
                    if (toolMatch.Success)
                    {
                        string inner = toolMatch.Groups[1].Value;
                        var items = QuotedStringRegex.Matches(inner);
                        foreach (System.Text.RegularExpressions.Match m in items)
                        {
                            string toolName = m.Groups[1].Value;
                            _toolActiveStates[toolName] = true;
                            loadedTools++;
                        }
                    }

                    SaveToolStates();
                    PopulateGameProfiles();
                    UpdateLatencyReductionBadge();
                    ShowNotificationBanner(string.Format("Profile imported. Loaded {0} tools from {1}", loadedTools, Path.GetFileName(ofd.FileName)));
                }
            }
            catch (Exception ex)
            {
                ShowNotificationBanner("Import Failed: " + ex.Message);
            }
        }

        private void UpdateViewSwitcherVisuals(string viewMode)
        {
            if (BtnViewCards == null || BtnViewList == null) return;
            if (string.Equals(_lastSyncedViewMode, viewMode, StringComparison.Ordinal)) return;
            _lastSyncedViewMode = viewMode;

            bool isCards = viewMode == "Cards";
            Brush activeBg = (Brush)FindResource("BgCard");
            Brush activeFg = (Brush)FindResource("TextPrimary");
            Brush inactiveFg = (Brush)FindResource("TextMuted");

            BtnViewCards.Background = isCards ? activeBg : Brushes.Transparent;
            BtnViewCards.Foreground = isCards ? activeFg : inactiveFg;
            BtnViewCards.FontWeight = isCards ? FontWeights.SemiBold : FontWeights.Medium;

            BtnViewList.Background = !isCards ? activeBg : Brushes.Transparent;
            BtnViewList.Foreground = !isCards ? activeFg : inactiveFg;
            BtnViewList.FontWeight = !isCards ? FontWeights.SemiBold : FontWeights.Medium;
        }

        private bool _isUpdatingSortVisuals = false;

        private void UpdateSortComboVisuals(string sortMode)
        {
            if (CmbSortGames == null) return;
            _isUpdatingSortVisuals = true;
            try
            {
                foreach (ComboBoxItem item in CmbSortGames.Items)
                {
                    if (item != null && item.Tag != null && item.Tag.ToString().Equals(sortMode, StringComparison.OrdinalIgnoreCase))
                    {
                        if (CmbSortGames.SelectedItem != item)
                        {
                            CmbSortGames.SelectedItem = item;
                        }
                        break;
                    }
                }
            }
            finally
            {
                _isUpdatingSortVisuals = false;
            }
        }

        private void AnimateViewTransition()
        {
            if (PnlGameProfilesList == null) return;
            var fadeAnim = new DoubleAnimation(0.25, 1.0, new Duration(TimeSpan.FromMilliseconds(180)))
            {
                EasingFunction = SharedEaseOut
            };
            var slideAnim = new DoubleAnimation(10.0, 0.0, new Duration(TimeSpan.FromMilliseconds(180)))
            {
                EasingFunction = SharedEaseOut
            };
            PnlGameProfilesList.BeginAnimation(UIElement.OpacityProperty, fadeAnim);
            var trans = PnlGameProfilesList.RenderTransform as TranslateTransform;
            if (trans == null || trans.IsFrozen)
            {
                PnlGameProfilesList.RenderTransform = new TranslateTransform(0, 0);
                trans = (TranslateTransform)PnlGameProfilesList.RenderTransform;
            }
            trans.BeginAnimation(TranslateTransform.YProperty, slideAnim);
        }

        private void BtnViewCards_Click(object sender, RoutedEventArgs e)
        {
            if (_monitorService == null || _monitorService.Settings == null) return;
            if (_monitorService.Settings.GameViewMode != "Cards")
            {
                _monitorService.Settings.GameViewMode = "Cards";
                _monitorService.Settings.Save();
                PopulateGameProfiles();
                AnimateViewTransition();
            }
        }

        private void BtnViewList_Click(object sender, RoutedEventArgs e)
        {
            if (_monitorService == null || _monitorService.Settings == null) return;
            if (_monitorService.Settings.GameViewMode != "Deck")
            {
                _monitorService.Settings.GameViewMode = "Deck";
                _monitorService.Settings.Save();
                PopulateGameProfiles();
                AnimateViewTransition();
            }
        }

        private void CmbSortGames_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isUpdatingSortVisuals || _isLoadingSettings || _monitorService == null || _monitorService.Settings == null) return;
            ComboBoxItem item = CmbSortGames.SelectedItem as ComboBoxItem;
            if (item != null && item.Tag != null)
            {
                string sortMode = item.Tag.ToString();
                if (_monitorService.Settings.GameSortMode != sortMode)
                {
                    _monitorService.Settings.GameSortMode = sortMode;
                    _monitorService.Settings.Save();
                    PopulateGameProfiles();
                }
            }
        }
    }
}
