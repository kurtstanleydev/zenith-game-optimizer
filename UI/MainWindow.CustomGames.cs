using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ZenithOptimizer.Models;
using ZenithOptimizer.Services;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private int _isScanningGames = 0;

        private void RefreshInstalledGamesAsync(bool forceRefresh, bool showToast)
        {
            if (_monitorService == null) return;
            if (Interlocked.CompareExchange(ref _isScanningGames, 1, 0) != 0) return;

            var snapshot = new List<GameProfile>(_monitorService.Profiles);
            Task.Run(() =>
            {
                try
                {
                    GameLauncherService.ScanAllLocalInstalledGames(snapshot, forceRefresh);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("[MainWindow.CustomGames] Async scan error: " + ex.Message);
                }
                finally
                {
                    Interlocked.Exchange(ref _isScanningGames, 0);
                    if (Dispatcher != null && !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                    {
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            PopulateGameProfiles();
                            if (showToast)
                            {
                                ShowNotificationBanner("Game library rescanned", "emerald");
                            }
                            _monitorService.MemoryService.TrimSelfMemory();
                        }));
                    }
                }
            });
        }

        private void BtnRescanGames_Click(object sender, RoutedEventArgs e)
        {
            RefreshInstalledGamesAsync(true, true);
        }

        private void BtnDetectGames_Click(object sender, RoutedEventArgs e)
        {
            if (PnlDiscoveredList == null || _monitorService == null) return;
            PnlDiscoveredList.Children.Clear();
            var apps = _monitorService.GetRunningUserApplications();

            if (apps.Count == 0)
            {
                TextBlock none = new TextBlock
                {
                    Text = "No active user windows found. Launch your game and click Scan Apps again.",
                    FontSize = 11,
                    Foreground = (SolidColorBrush)FindResource("TextSecondary"),
                    Margin = new Thickness(0, 4, 0, 4)
                };
                PnlDiscoveredList.Children.Add(none);
            }
            else
            {
                foreach (var app in apps)
                {
                    Border item = new Border
                    {
                        Background = (SolidColorBrush)FindResource("BgSunken"),
                        BorderBrush = (SolidColorBrush)FindResource("BorderSubtle"),
                        BorderThickness = new Thickness(1),
                        CornerRadius = new CornerRadius(6),
                        Padding = new Thickness(12, 8, 12, 8),
                        Margin = new Thickness(0, 0, 0, 6)
                    };

                    Grid g = new Grid();
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    StackPanel sp = new StackPanel();
                    TextBlock nameTxt = new TextBlock
                    {
                        Text = app.WindowTitle,
                        FontSize = 12,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = (SolidColorBrush)FindResource("TextPrimary"),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    };
                    TextBlock procTxt = new TextBlock
                    {
                        Text = "Process: " + app.ProcessName + ".exe (PID " + app.ProcessId + ")",
                        FontSize = 10,
                        Foreground = (SolidColorBrush)FindResource("TextMuted")
                    };
                    sp.Children.Add(nameTxt);
                    sp.Children.Add(procTxt);
                    Grid.SetColumn(sp, 0);
                    g.Children.Add(sp);

                    Button addBtn = new Button
                    {
                        Content = "+ Add to Zenith",
                        Style = (Style)FindResource("AccentBtn"),
                        FontSize = 11,
                        Padding = new Thickness(10, 4, 10, 4),
                        VerticalAlignment = VerticalAlignment.Center,
                        Tag = app
                    };
                    addBtn.Click += (btnSender, btnArgs) =>
                    {
                        var targetApp = (RunningAppInfo)((Button)btnSender).Tag;
                        string exePath = TryResolveProcessPath(targetApp.ProcessId);
                        var added = _monitorService.AddAndPersistCustomProfile(targetApp.WindowTitle, targetApp.ProcessName, "User Game", exePath);
                        if (added != null && !string.IsNullOrEmpty(exePath))
                        {
                            ExtractCustomIconAsync(added, exePath);
                        }
                        PopulateGameProfiles();
                        if (PnlDiscoveredApps != null) PnlDiscoveredApps.Visibility = Visibility.Collapsed;
                        Log("Added detected game: " + targetApp.WindowTitle + " (" + targetApp.ProcessName + ".exe)");
                        ShowNotificationBanner("Added " + targetApp.WindowTitle, "emerald");
                    };
                    Grid.SetColumn(addBtn, 1);
                    g.Children.Add(addBtn);

                    item.Child = g;
                    PnlDiscoveredList.Children.Add(item);
                }
            }

            if (PnlDiscoveredApps != null) PnlDiscoveredApps.Visibility = Visibility.Visible;
        }

        private static string TryResolveProcessPath(int pid)
        {
            try
            {
                using (Process proc = Process.GetProcessById(pid))
                {
                    return proc.MainModule != null ? proc.MainModule.FileName : null;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("[MainWindow.CustomGames] Process path lookup skipped: " + ex.Message);
                return null;
            }
        }

        private void ExtractCustomIconAsync(GameProfile profile, string exePath)
        {
            if (profile == null || string.IsNullOrEmpty(exePath)) return;
            Task.Run(() =>
            {
                try
                {
                    var icon = GameLauncherService.ExtractGameIcon(exePath);
                    if (icon != null)
                    {
                        profile.IconImage = icon;
                        if (Dispatcher != null && !Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                        {
                            Dispatcher.BeginInvoke(new Action(PopulateGameProfiles));
                        }
                    }
                }
                catch (Exception ex) { Debug.WriteLine("[MainWindow.CustomGames] Icon extract error: " + ex.Message); }
            });
        }

        private void BtnCloseDiscovered_Click(object sender, RoutedEventArgs e)
        {
            if (PnlDiscoveredApps != null) PnlDiscoveredApps.Visibility = Visibility.Collapsed;
        }

        private void BtnAddCustomGame_Click(object sender, RoutedEventArgs e)
        {
            Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Filter = "Executable files (*.exe)|*.exe|All files (*.*)|*.*";
            dlg.Title = "Select Game Executable to Optimize";

            bool? result = dlg.ShowDialog();
            if (result == true)
            {
                string exeName = Path.GetFileNameWithoutExtension(dlg.FileName);
                var added = _monitorService.AddAndPersistCustomProfile(exeName, exeName, "Custom Game", dlg.FileName);
                if (added != null)
                {
                    ExtractCustomIconAsync(added, dlg.FileName);
                }
                PopulateGameProfiles();
                Log("Added custom game profile: " + exeName + " (" + exeName + ".exe)");
                ShowNotificationBanner("Added " + exeName, "emerald");
            }
        }

        private void RemoveCustomGame(GameProfile profile)
        {
            if (profile == null || !profile.IsCustom || _monitorService == null) return;

            if (_monitorService.RemoveCustomProfile(profile.Id))
            {
                PopulateGameProfiles();
                SyncActionButtonVisuals();
                Log("Removed custom game profile: " + profile.Name);
                ShowNotificationBanner("Removed " + profile.Name, "info");
            }
        }

        private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                if (NavGames != null && NavGames.IsChecked != true)
                {
                    NavGames.IsChecked = true;
                }
                if (TxtSearchGames != null)
                {
                    TxtSearchGames.Focus();
                    TxtSearchGames.SelectAll();
                }
                e.Handled = true;
            }
            else if (e.Key == Key.F5 && ViewGames != null && ViewGames.Visibility == Visibility.Visible)
            {
                RefreshInstalledGamesAsync(true, true);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && PnlDiscoveredApps != null && PnlDiscoveredApps.Visibility == Visibility.Visible &&
                     (TxtSearchGames == null || !TxtSearchGames.IsKeyboardFocused))
            {
                PnlDiscoveredApps.Visibility = Visibility.Collapsed;
                e.Handled = true;
            }
        }

        private System.Windows.Threading.DispatcherTimer _searchDebounceTimer;

        private void TxtSearchGames_TextChanged(object sender, TextChangedEventArgs e)
        {
            bool hasQuery = TxtSearchGames != null && !string.IsNullOrEmpty(TxtSearchGames.Text);
            if (TxtSearchPlaceholder != null)
            {
                TxtSearchPlaceholder.Visibility = hasQuery ? Visibility.Collapsed : Visibility.Visible;
            }
            if (BtnClearSearch != null)
            {
                BtnClearSearch.Visibility = hasQuery ? Visibility.Visible : Visibility.Collapsed;
            }

            if (!hasQuery)
            {
                if (_searchDebounceTimer != null) _searchDebounceTimer.Stop();
                PopulateGameProfiles();
                return;
            }

            if (_searchDebounceTimer == null)
            {
                _searchDebounceTimer = new System.Windows.Threading.DispatcherTimer();
                _searchDebounceTimer.Interval = TimeSpan.FromMilliseconds(75);
                _searchDebounceTimer.Tick += delegate
                {
                    _searchDebounceTimer.Stop();
                    PopulateGameProfiles();
                };
            }
            else
            {
                _searchDebounceTimer.Stop();
            }
            _searchDebounceTimer.Start();
        }

        private void TxtSearchGames_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (TxtSearchGames != null)
                {
                    TxtSearchGames.Text = string.Empty;
                }
                e.Handled = true;
            }
        }

        private void BtnClearSearch_Click(object sender, RoutedEventArgs e)
        {
            if (TxtSearchGames != null)
            {
                TxtSearchGames.Text = string.Empty;
                TxtSearchGames.Focus();
            }
        }
    }
}
