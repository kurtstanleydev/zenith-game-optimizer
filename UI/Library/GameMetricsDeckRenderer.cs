using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ZenithOptimizer.Models;
using Ellipse = System.Windows.Shapes.Ellipse;

namespace ZenithOptimizer.UI.Library
{
    public static class GameMetricsDeckRenderer
    {
        private static SolidColorBrush B(byte a, byte r, byte g, byte b) { var br = new SolidColorBrush(Color.FromArgb(a, r, g, b)); if (br.CanFreeze) br.Freeze(); return br; }
        private static readonly SolidColorBrush ReadyBgBrush = B(20, 148, 163, 184), ReadyBorderBrush = B(55, 148, 163, 184);
        private static readonly SolidColorBrush TimerBgBrush = B(22, 245, 158, 11), TimerBorderBrush = B(65, 245, 158, 11);
        private static readonly FontFamily MonoFont = new FontFamily("Consolas, Segoe UI");

        private static Grid BuildColumnGrid()
        {
            var grid = new Grid { Background = Brushes.Transparent };
            foreach (double w in new[] { 1.9, 0.9, 1.2, 1.0, 1.0 }) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            return grid;
        }

        public static Border CreateMetricsMatrixHeader(Func<string, object> findResource)
        {
            var grid = BuildColumnGrid();
            Brush muted = (Brush)findResource("TextMuted");
            string[] cols = { "TITLE", "STATUS", "PACING", "TIMER", "CATEGORY", "ACTIONS" };
            for (int i = 0; i < cols.Length; i++)
            {
                var tb = new TextBlock { Text = cols[i], FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = muted, VerticalAlignment = VerticalAlignment.Center, Margin = i == 5 ? new Thickness(0, 0, 10, 0) : new Thickness(0) };
                Grid.SetColumn(tb, i); grid.Children.Add(tb);
            }
            return new Border { Background = (Brush)findResource("BgSunken"), BorderBrush = (Brush)findResource("BorderSubtle"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 6), Child = grid };
        }

        public static Border CreateGameProfileMetricsRow(GameProfile profile, Func<string, object> findResource, Action<GameProfile> onSpotlight, Action<GameProfile> onToggleFavorite, Action<GameProfile, Button> onBoost, Func<GameProfile, Border> onBuildToolsPanel, Action<Border, GameProfile> onAttachDragDrop, Action<GameProfile> onRemoveCustom = null)
        {
            string monogram; Color unused;
            GameCardRenderer.GetGameBadgeInfo(profile.Name, out monogram, out unused);

            Brush bgCard = (Brush)findResource("BgCard"), bgHover = (Brush)findResource("BgCardHover"), bgSunken = (Brush)findResource("BgSunken");
            Brush borderCard = (Brush)findResource("BorderCard"), borderStrong = (Brush)findResource("BorderStrong"), borderSubtle = (Brush)findResource("BorderSubtle");
            Brush textPrimary = (Brush)findResource("TextPrimary"), textSecondary = (Brush)findResource("TextSecondary"), textMuted = (Brush)findResource("TextMuted");

            var row = new Border
            {
                Background = bgCard, BorderBrush = profile.IsActive ? GameCardRenderer.ActiveAccentBrush : borderCard,
                BorderThickness = profile.IsActive ? new Thickness(3, 1, 1, 1) : new Thickness(1),
                CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 5), Cursor = Cursors.Hand
            };
            GameCardRenderer.AttachHoverStyle(row, profile, bgCard, bgHover, borderCard, borderStrong);

            var rowContainer = new StackPanel();
            var grid = BuildColumnGrid();

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var grip = GameCardRenderer.CreateGripHandle(findResource); grip.Height = 22; grip.Margin = new Thickness(0, 0, 6, 0);
            titleStack.Children.Add(grip);
            titleStack.Children.Add(GameCardRenderer.CreateFavoriteButton(profile, textMuted, onToggleFavorite));
            titleStack.Children.Add(GameCardRenderer.CreateGameIconBadge(profile, monogram.Length > 2 ? monogram.Substring(0, 2) : monogram, 26, 18, 9.5, 5, new Thickness(0, 0, 8, 0), bgSunken, borderSubtle, textPrimary));
            titleStack.Children.Add(new TextBlock { Text = profile.Name, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = textPrimary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(titleStack, 0); grid.Children.Add(titleStack);

            var statusContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (profile.IsActive) statusContent.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = GameCardRenderer.ActiveAccentBrush, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center });
            statusContent.Children.Add(new TextBlock { Text = profile.IsActive ? "ACTIVE" : "READY", FontSize = 9, FontWeight = FontWeights.Bold, Foreground = profile.IsActive ? GameCardRenderer.ActiveAccentBrush : textSecondary });
            var statusPill = new Border { Background = profile.IsActive ? GameCardRenderer.ActiveBgBrush : ReadyBgBrush, BorderBrush = profile.IsActive ? GameCardRenderer.ActiveBorderBrush : ReadyBorderBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Child = statusContent };
            Grid.SetColumn(statusPill, 1); grid.Children.Add(statusPill);

            var fpsTxt = new TextBlock { Text = profile.TargetPacing ?? "Optimized", FontSize = 11, FontFamily = MonoFont, Foreground = textSecondary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(fpsTxt, 2); grid.Children.Add(fpsTxt);

            var timerPill = new Border { Background = TimerBgBrush, BorderBrush = TimerBorderBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 2, 6, 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Child = new TextBlock { Text = "0.500 ms", FontSize = 9.5, FontFamily = MonoFont, FontWeight = FontWeights.SemiBold, Foreground = GameCardRenderer.FavoriteBrush } };
            Grid.SetColumn(timerPill, 3); grid.Children.Add(timerPill);

            var catTxt = new TextBlock { Text = profile.Category ?? "Game", FontSize = 11, Foreground = textSecondary, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(catTxt, 4); grid.Children.Add(catTxt);

            Action toggleTools;
            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            btnPanel.Children.Add(GameCardRenderer.CreateBoostButton(profile, findResource, "Boost", new Thickness(11, 4, 11, 4), 11, new Thickness(0, 0, 6, 0), onBoost));
            btnPanel.Children.Add(GameCardRenderer.CreateToolsToggleButton(profile, rowContainer, findResource, textSecondary, 11, new Thickness(9, 4, 9, 4), onBuildToolsPanel, out toggleTools));
            if (profile.IsCustom && onRemoveCustom != null) { var rm = GameCardRenderer.CreateRemoveCustomButton(profile, findResource, textMuted, onRemoveCustom); rm.Width = 24; rm.Height = 24; btnPanel.Children.Add(rm); }
            Grid.SetColumn(btnPanel, 5); grid.Children.Add(btnPanel);
            grid.MouseLeftButtonUp += (s, e) => toggleTools();

            rowContainer.Children.Add(grid);
            row.Child = rowContainer;
            if (onAttachDragDrop != null) onAttachDragDrop(row, profile);
            return row;
        }
    }
}
