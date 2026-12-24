using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZenithOptimizer.Models;
using ZenithOptimizer.UI;
using ZenithOptimizer.UI.Library;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private GameDragDropManager _gameDragDropManager;
        private string _lastProfilesRenderSignature;

        private GameDragDropManager DragDropManager { get { return _gameDragDropManager ?? (_gameDragDropManager = new GameDragDropManager(ReorderCustomGames)); } }

        private void PopulateGameProfiles()
        {
            if (PnlGameProfilesList == null || _monitorService == null) return;
            var favs = _monitorService.Settings.FavoriteGameIds;
            HashSet<string> favSet = (favs != null && favs.Count > 0) ? new HashSet<string>(favs) : null;
            foreach (var p in _monitorService.Profiles) p.IsFavorite = favSet != null && favSet.Contains(p.Id);

            string query = (TxtSearchGames != null && !string.IsNullOrWhiteSpace(TxtSearchGames.Text)) ? TxtSearchGames.Text.Trim() : null;
            int totalInstalled;
            var list = GameSearchFilter.FilterProfiles(_monitorService.Profiles, query, out totalInstalled);
            string sortMode = _monitorService.Settings.GameSortMode ?? "Custom";
            GameSearchFilter.SortProfiles(list, sortMode, _monitorService.Settings.CustomGameOrder);

            SetTextIfChanged(TxtGamesCountBadge, GameSearchFilter.FormatCountBadge(list.Count, totalInstalled, !string.IsNullOrEmpty(query)));
            SetTextIfChanged(TxtNavGamesCount, totalInstalled.ToString());

            string viewMode = _monitorService.Settings.GameViewMode ?? "Cards";
            UpdateViewSwitcherVisuals(viewMode);
            UpdateSortComboVisuals(sortMode);

            string sig = GameSearchFilter.ComputeRenderSignature(list, viewMode, sortMode, query, _isDarkMode);
            if (string.Equals(_lastProfilesRenderSignature, sig, StringComparison.Ordinal) && PnlGameProfilesList.Children.Count > 0) return;
            _lastProfilesRenderSignature = sig;

            if (_fpsLockStateHandler != null) { FpsMeterOverlay.Instance.OnLockStateChanged -= _fpsLockStateHandler; _fpsLockStateHandler = null; }
            PnlGameProfilesList.Children.Clear();

            if (list.Count == 0)
            {
                PnlGameProfilesList.Children.Add(GameCardRenderer.CreateEmptyStateCard(query, FindResource,
                    () => { if (TxtSearchGames != null) TxtSearchGames.Text = string.Empty; },
                    () => BtnDetectGames_Click(null, null), () => BtnAddCustomGame_Click(null, null)));
                return;
            }

            bool deck = viewMode == "List" || viewMode == "Deck";
            if (deck) PnlGameProfilesList.Children.Add(GameMetricsDeckRenderer.CreateMetricsMatrixHeader(FindResource));

            foreach (var profile in list)
            {
                PnlGameProfilesList.Children.Add(deck
                    ? GameMetricsDeckRenderer.CreateGameProfileMetricsRow(profile, FindResource, AnimateHeroSpotlight, ToggleGameFavorite, HandleGameBoost, BuildGameSpecificToolsPanel, (el, p) => DragDropManager.Attach(el, p), RemoveCustomGame)
                    : GameCardRenderer.CreateGameProfileCard(profile, FindResource, AnimateHeroSpotlight, ToggleGameFavorite, HandleGameBoost, BuildGameSpecificToolsPanel, (el, p) => DragDropManager.Attach(el, p), RemoveCustomGame));
            }
        }

        private void HandleGameBoost(GameProfile p, Button actionBtn)
        {
            string statusMsg;
            bool launched = _monitorService.ForceOptimizeGame(p, true, out statusMsg);
            if (actionBtn != null)
            {
                actionBtn.Content = launched ? "Active" : "Pre-Armed";
                actionBtn.Style = (Style)FindResource("SecondaryBtn");
                actionBtn.Background = FrozenTheme.EmeraldBgBrush;
                actionBtn.BorderBrush = FrozenTheme.EmeraldBrush;
                actionBtn.Foreground = FrozenTheme.EmeraldBrush;
            }
            if (TxtFooterStatus != null) TxtFooterStatus.Text = statusMsg;
            if (DashHeroTitle != null) DashHeroTitle.Text = p.Name + (launched ? " (Active & Optimized)" : " (Pre-Armed)");
            if (DashHeroDesc != null) DashHeroDesc.Text = statusMsg;
            ShowNotificationBanner(launched ? (p.Name + " Active & Optimized") : (p.Name + " Pre-Armed for Low Latency"), "emerald");
            UpdateEnginePulseBadge((launched ? "Boosted (" : "Pre-Armed (") + p.Name + ")", Color.FromRgb(16, 185, 129));
            AnimateHeroText();
        }

        private void AnimateHeroSpotlight(GameProfile profile)
        {
            if (profile == null) return;
            if (DashHeroTitle != null) DashHeroTitle.Text = profile.Name;
            if (DashHeroDesc != null) DashHeroDesc.Text = string.Format("{0} · Target: {1} · {2}", profile.Category, profile.TargetPacing, profile.Description);
            AnimateHeroText();
        }

        private void AnimateHeroText()
        {
            var fade = new DoubleAnimation(0.4, 1.0, new Duration(TimeSpan.FromMilliseconds(200))) { EasingFunction = SharedEaseOut };
            if (DashHeroTitle != null) DashHeroTitle.BeginAnimation(UIElement.OpacityProperty, fade);
            if (DashHeroDesc != null) DashHeroDesc.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private void ReorderCustomGames(string sourceId, string targetId)
        {
            if (_monitorService == null || _monitorService.Settings == null) return;
            string movedName;
            if (GameDragDropManager.Reorder(_monitorService.Settings, _monitorService.Profiles, sourceId, targetId, out movedName))
            {
                PopulateGameProfiles();
                ShowNotificationBanner("Reordered: " + movedName, "emerald");
            }
        }

        private void ToggleGameFavorite(GameProfile profile)
        {
            if (profile == null || _monitorService == null || _monitorService.Settings == null) return;
            profile.IsFavorite = !profile.IsFavorite;
            var favs = _monitorService.Settings.FavoriteGameIds ?? (_monitorService.Settings.FavoriteGameIds = new List<string>());
            if (profile.IsFavorite) { if (!favs.Contains(profile.Id)) favs.Add(profile.Id); }
            else favs.Remove(profile.Id);
            _monitorService.Settings.Save();
            PopulateGameProfiles();
        }
    }
}
