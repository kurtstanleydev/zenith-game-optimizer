using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ZenithOptimizer.Models;
using Ellipse = System.Windows.Shapes.Ellipse;
using VectorPath = System.Windows.Shapes.Path;

namespace ZenithOptimizer.UI.Library
{
    public static partial class GameCardRenderer
    {
        private static readonly Geometry EmptySearchGeom = FreezeGeom(Geometry.Parse("M 6,6 A 5,5 0 1,1 6,16 A 5,5 0 1,1 6,6 Z M 14,14 L 18,18"));
        private static readonly Geometry EmptyGamepadGeom = FreezeGeom(Geometry.Parse("M 2,7 A 5,5 0 0,1 18,7 L 18,13 A 2,2 0 0,1 15,15 L 14,13 L 6,13 L 5,15 A 2,2 0 0,1 2,13 Z M 5,6 L 7,6 M 6,5 L 6,7 M 13,6 L 15,6"));

        private struct BadgeDef
        {
            public string[] Keys;
            public string Monogram;
            public Color Color;
        }

        private static readonly BadgeDef[] BadgeTable = new[]
        {
            new BadgeDef { Keys = new[] { "mobile legends", "bluestacks", "mlbb" }, Monogram = "MLBB", Color = Color.FromRgb(6, 182, 212) },
            new BadgeDef { Keys = new[] { "valorant" }, Monogram = "VAL", Color = Color.FromRgb(244, 63, 94) },
            new BadgeDef { Keys = new[] { "bloodborne", "blood born" }, Monogram = "BB", Color = Color.FromRgb(168, 85, 247) },
            new BadgeDef { Keys = new[] { "black flag", "ac4" }, Monogram = "AC4", Color = Color.FromRgb(14, 165, 233) },
            new BadgeDef { Keys = new[] { "creed", "unity" }, Monogram = "ACU", Color = Color.FromRgb(245, 158, 11) },
            new BadgeDef { Keys = new[] { "magic chess", "mcgg" }, Monogram = "MCGG", Color = Color.FromRgb(16, 185, 129) },
            new BadgeDef { Keys = new[] { "league", "lol" }, Monogram = "LOL", Color = Color.FromRgb(217, 119, 6) },
            new BadgeDef { Keys = new[] { "tekken" }, Monogram = "TK7", Color = Color.FromRgb(249, 115, 22) },
            new BadgeDef { Keys = new[] { "counter-strike", "cs2" }, Monogram = "CS2", Color = Color.FromRgb(234, 179, 8) },
            new BadgeDef { Keys = new[] { "roblox" }, Monogram = "RBLX", Color = Color.FromRgb(59, 130, 246) },
            new BadgeDef { Keys = new[] { "dota" }, Monogram = "DOTA", Color = Color.FromRgb(239, 68, 68) },
            new BadgeDef { Keys = new[] { "minecraft" }, Monogram = "MC", Color = Color.FromRgb(34, 197, 94) },
            new BadgeDef { Keys = new[] { "wuthering", "wuwa" }, Monogram = "WW", Color = Color.FromRgb(20, 184, 166) }
        };

        internal static Button CreateFavoriteButton(GameProfile profile, Brush textMuted, Action<GameProfile> onToggleFavorite)
        {
            var star = new VectorPath
            {
                Data = StarGeom, Width = 12, Height = 12, Stretch = Stretch.Uniform,
                Fill = profile.IsFavorite ? FavoriteBrush : Brushes.Transparent,
                Stroke = profile.IsFavorite ? FavoriteBrush : textMuted, StrokeThickness = 1.2,
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center
            };
            var btn = new Button
            {
                Content = star, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0), Padding = new Thickness(2), Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center,
                ToolTip = profile.IsFavorite ? "Remove from Favorites" : "Add to Favorites"
            };
            btn.Click += (s, e) => { e.Handled = true; if (onToggleFavorite != null) onToggleFavorite(profile); };
            return btn;
        }

        internal static Button CreateRemoveCustomButton(GameProfile profile, Func<string, object> findResource, Brush textMuted, Action<GameProfile> onRemoveCustom)
        {
            var cross = new VectorPath
            {
                Data = RemoveCrossGeom, Width = 9, Height = 9, Stroke = textMuted, StrokeThickness = 1.4,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            var btn = new Button
            {
                Content = cross, Style = (Style)findResource("GhostBtn"), Width = 28, Height = 28,
                Padding = new Thickness(0), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Remove custom game profile"
            };
            btn.MouseEnter += (s, e) => cross.Stroke = CrimsonBrush;
            btn.MouseLeave += (s, e) => cross.Stroke = textMuted;
            btn.Click += (s, e) => { e.Handled = true; if (onRemoveCustom != null) onRemoveCustom(profile); };
            return btn;
        }

        public static Border CreateGripHandle(Func<string, object> findResource)
        {
            var gripHandle = new Border
            {
                Width = 18, Height = 32, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.SizeAll, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Drag handle to reorder"
            };
            var dots = new Grid { Width = 10, Height = 18, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            foreach (double w in new[] { 4.0, 2.0, 4.0 }) dots.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w) });
            foreach (double h in new[] { 4.0, 3.0, 4.0, 3.0, 4.0 }) dots.RowDefinitions.Add(new RowDefinition { Height = new GridLength(h) });

            var textMuted = (SolidColorBrush)findResource("TextMuted");
            var bgSunken = (SolidColorBrush)findResource("BgSunken");
            var borderSubtle = (SolidColorBrush)findResource("BorderSubtle");
            var accentAction = (SolidColorBrush)findResource("AccentAction");

            foreach (int r in new[] { 0, 2, 4 })
                foreach (int c in new[] { 0, 2 })
                {
                    var dot = new Ellipse { Width = 3, Height = 3, Fill = textMuted, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                    Grid.SetRow(dot, r); Grid.SetColumn(dot, c); dots.Children.Add(dot);
                }

            gripHandle.Child = dots;
            gripHandle.MouseEnter += (s, e) => { gripHandle.Background = bgSunken; gripHandle.BorderBrush = borderSubtle; foreach (UIElement ch in dots.Children) if (ch is Ellipse) ((Ellipse)ch).Fill = accentAction; };
            gripHandle.MouseLeave += (s, e) => { gripHandle.Background = Brushes.Transparent; gripHandle.BorderBrush = Brushes.Transparent; foreach (UIElement ch in dots.Children) if (ch is Ellipse) ((Ellipse)ch).Fill = textMuted; };
            return gripHandle;
        }

        public static void GetGameBadgeInfo(string gameName, out string monogram, out Color accentColor)
        {
            string lower = (gameName ?? "").ToLowerInvariant();
            for (int i = 0; i < BadgeTable.Length; i++)
                for (int k = 0; k < BadgeTable[i].Keys.Length; k++)
                    if (lower.Contains(BadgeTable[i].Keys[k])) { monogram = BadgeTable[i].Monogram; accentColor = BadgeTable[i].Color; return; }
            monogram = "GAME"; accentColor = Color.FromRgb(139, 92, 246);
        }

        public static Border CreateEmptyStateCard(string searchQuery, Func<string, object> findResource, Action onClearSearch, Action onScanRunning, Action onAddCustom)
        {
            bool isSearch = !string.IsNullOrEmpty(searchQuery);
            var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            stack.Children.Add(new Border
            {
                Width = 44, Height = 44, CornerRadius = new CornerRadius(22),
                Background = (SolidColorBrush)findResource("BgSunken"), BorderBrush = (SolidColorBrush)findResource("BorderSubtle"),
                BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 10),
                Child = new VectorPath { Data = isSearch ? EmptySearchGeom : EmptyGamepadGeom, Stroke = (SolidColorBrush)findResource("TextMuted"), StrokeThickness = isSearch ? 1.6 : 1.4, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            stack.Children.Add(new TextBlock { Text = isSearch ? string.Format("No games matching \"{0}\"", searchQuery) : "No Installed Games Detected", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = (SolidColorBrush)findResource("TextPrimary"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
            stack.Children.Add(new TextBlock { Text = isSearch ? "Try another title or executable name, or clear the search filter." : "Scan running windows or add a custom game executable.", FontSize = 11.5, Foreground = (SolidColorBrush)findResource("TextSecondary"), HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });

            if (isSearch)
            {
                var clearBtn = new Button { Content = "Clear Search", Style = (Style)findResource("SecondaryBtn"), FontSize = 11.5, Padding = new Thickness(14, 6, 14, 6), HorizontalAlignment = HorizontalAlignment.Center };
                clearBtn.Click += (s, e) => { if (onClearSearch != null) onClearSearch(); };
                stack.Children.Add(clearBtn);
            }
            else
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                var scanBtn = new Button { Content = "Scan Running Windows", Style = (Style)findResource("AccentBtn"), FontSize = 11, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
                scanBtn.Click += (s, e) => { if (onScanRunning != null) onScanRunning(); };
                var addBtn = new Button { Content = "+ Add Executable (.exe)", Style = (Style)findResource("SecondaryBtn"), FontSize = 11, Padding = new Thickness(12, 6, 12, 6) };
                addBtn.Click += (s, e) => { if (onAddCustom != null) onAddCustom(); };
                row.Children.Add(scanBtn); row.Children.Add(addBtn);
                stack.Children.Add(row);
            }

            return new Border
            {
                Background = (SolidColorBrush)findResource("BgCard"), BorderBrush = (SolidColorBrush)findResource("BorderCard"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Padding = new Thickness(24, 28, 24, 28),
                Margin = new Thickness(0, 0, 0, 10), HorizontalAlignment = HorizontalAlignment.Stretch, Child = stack
            };
        }
    }
}
