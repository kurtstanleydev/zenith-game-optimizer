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
        internal static Button CreateFavoriteButton(GameProfile profile, Brush textMuted, Action<GameProfile> onToggleFavorite)
        {
            VectorPath starPath = new VectorPath
            {
                Data = StarGeom,
                Width = 12,
                Height = 12,
                Stretch = Stretch.Uniform,
                Fill = profile.IsFavorite ? FavoriteBrush : Brushes.Transparent,
                Stroke = profile.IsFavorite ? FavoriteBrush : textMuted,
                StrokeThickness = 1.2,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            Button favBtn = new Button
            {
                Content = starPath,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(2),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = profile.IsFavorite ? "Remove from Favorites" : "Add to Favorites"
            };
            favBtn.Click += (s, e) =>
            {
                e.Handled = true;
                if (onToggleFavorite != null) onToggleFavorite(profile);
            };
            return favBtn;
        }

        internal static Button CreateRemoveCustomButton(GameProfile profile, Func<string, object> findResource, Brush textMuted, Action<GameProfile> onRemoveCustom)
        {
            VectorPath cross = new VectorPath
            {
                Data = RemoveCrossGeom,
                Width = 9,
                Height = 9,
                Stroke = textMuted,
                StrokeThickness = 1.4,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Button removeBtn = new Button
            {
                Content = cross,
                Style = (Style)findResource("GhostBtn"),
                Width = 28,
                Height = 28,
                Padding = new Thickness(0),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Remove custom game profile"
            };
            removeBtn.MouseEnter += (s, e) => { cross.Stroke = CrimsonBrush; };
            removeBtn.MouseLeave += (s, e) => { cross.Stroke = textMuted; };
            removeBtn.Click += (s, e) =>
            {
                e.Handled = true;
                if (onRemoveCustom != null) onRemoveCustom(profile);
            };
            return removeBtn;
        }

        public static Border CreateGripHandle(Func<string, object> findResource)
        {
            Border gripHandle = new Border
            {
                Width = 18,
                Height = 32,
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.SizeAll,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Drag handle to reorder in library (Custom Order)"
            };

            Grid gripDots = new Grid
            {
                Width = 10,
                Height = 18,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            gripDots.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            gripDots.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2) });
            gripDots.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            gripDots.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4) });
            gripDots.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3) });
            gripDots.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4) });
            gripDots.RowDefinitions.Add(new RowDefinition { Height = new GridLength(3) });
            gripDots.RowDefinitions.Add(new RowDefinition { Height = new GridLength(4) });

            SolidColorBrush textMutedBrush = (SolidColorBrush)findResource("TextMuted");
            SolidColorBrush bgSunkenBrush = (SolidColorBrush)findResource("BgSunken");
            SolidColorBrush borderSubtleBrush = (SolidColorBrush)findResource("BorderSubtle");
            SolidColorBrush accentActionBrush = (SolidColorBrush)findResource("AccentAction");

            Action<int, int> addDot = (row, col) =>
            {
                Ellipse dot = new Ellipse
                {
                    Width = 3,
                    Height = 3,
                    Fill = textMutedBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetRow(dot, row);
                Grid.SetColumn(dot, col);
                gripDots.Children.Add(dot);
            };

            addDot(0, 0); addDot(0, 2);
            addDot(2, 0); addDot(2, 2);
            addDot(4, 0); addDot(4, 2);

            gripHandle.Child = gripDots;
            gripHandle.MouseEnter += (s, e) =>
            {
                gripHandle.Background = bgSunkenBrush;
                gripHandle.BorderBrush = borderSubtleBrush;
                foreach (UIElement child in gripDots.Children)
                {
                    var el = child as Ellipse;
                    if (el != null) el.Fill = accentActionBrush;
                }
            };
            gripHandle.MouseLeave += (s, e) =>
            {
                gripHandle.Background = Brushes.Transparent;
                gripHandle.BorderBrush = Brushes.Transparent;
                foreach (UIElement child in gripDots.Children)
                {
                    var el = child as Ellipse;
                    if (el != null) el.Fill = textMutedBrush;
                }
            };

            return gripHandle;
        }

        public static void GetGameBadgeInfo(string gameName, out string monogram, out Color accentColor)
        {
            string lower = (gameName ?? "").ToLowerInvariant();
            if (lower.Contains("mobile legends") || lower.Contains("bluestacks") || lower.Contains("mlbb"))
            {
                monogram = "MLBB";
                accentColor = Color.FromRgb(6, 182, 212); // Cyan
            }
            else if (lower.Contains("valorant"))
            {
                monogram = "VAL";
                accentColor = Color.FromRgb(244, 63, 94); // Rose
            }
            else if (lower.Contains("bloodborne") || lower.Contains("blood born"))
            {
                monogram = "BB";
                accentColor = Color.FromRgb(168, 85, 247); // Violet
            }
            else if (lower.Contains("black flag") || lower.Contains("ac4"))
            {
                monogram = "AC4";
                accentColor = Color.FromRgb(14, 165, 233); // Caribbean Blue
            }
            else if (lower.Contains("creed") || lower.Contains("unity"))
            {
                monogram = "ACU";
                accentColor = Color.FromRgb(245, 158, 11); // Amber
            }
            else if (lower.Contains("magic chess") || lower.Contains("mcgg"))
            {
                monogram = "MCGG";
                accentColor = Color.FromRgb(16, 185, 129); // Emerald
            }
            else if (lower.Contains("league") || lower.Contains("lol"))
            {
                monogram = "LOL";
                accentColor = Color.FromRgb(217, 119, 6); // Warm Gold
            }
            else if (lower.Contains("tekken"))
            {
                monogram = "TK7";
                accentColor = Color.FromRgb(249, 115, 22); // Orange
            }
            else if (lower.Contains("counter-strike") || lower.Contains("cs2"))
            {
                monogram = "CS2";
                accentColor = Color.FromRgb(234, 179, 8); // Yellow-gold
            }
            else if (lower.Contains("roblox"))
            {
                monogram = "RBLX";
                accentColor = Color.FromRgb(59, 130, 246); // Blue
            }
            else if (lower.Contains("dota"))
            {
                monogram = "DOTA";
                accentColor = Color.FromRgb(239, 68, 68); // Red
            }
            else if (lower.Contains("minecraft"))
            {
                monogram = "MC";
                accentColor = Color.FromRgb(34, 197, 94); // Green
            }
            else if (lower.Contains("wuthering") || lower.Contains("wuwa"))
            {
                monogram = "WW";
                accentColor = Color.FromRgb(20, 184, 166); // Teal
            }
            else
            {
                monogram = "GAME";
                accentColor = Color.FromRgb(139, 92, 246); // Purple
            }
        }

        private static readonly Geometry EmptySearchGeom = FreezeGeom(Geometry.Parse("M 6,6 A 5,5 0 1,1 6,16 A 5,5 0 1,1 6,6 Z M 14,14 L 18,18"));
        private static readonly Geometry EmptyGamepadGeom = FreezeGeom(Geometry.Parse("M 2,7 A 5,5 0 0,1 18,7 L 18,13 A 2,2 0 0,1 15,15 L 14,13 L 6,13 L 5,15 A 2,2 0 0,1 2,13 Z M 5,6 L 7,6 M 6,5 L 6,7 M 13,6 L 15,6"));

        public static Border CreateEmptyStateCard(string searchQuery, Func<string, object> findResource, Action onClearSearch, Action onScanRunning, Action onAddCustom)
        {
            Border emptyCard = new Border
            {
                Background = (SolidColorBrush)findResource("BgCard"),
                BorderBrush = (SolidColorBrush)findResource("BorderCard"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(24, 28, 24, 28),
                Margin = new Thickness(0, 0, 0, 10),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            StackPanel emptyStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };

            if (!string.IsNullOrEmpty(searchQuery))
            {
                Border iconBadge = new Border
                {
                    Width = 44,
                    Height = 44,
                    CornerRadius = new CornerRadius(22),
                    Background = (SolidColorBrush)findResource("BgSunken"),
                    BorderBrush = (SolidColorBrush)findResource("BorderSubtle"),
                    BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 10),
                    Child = new System.Windows.Shapes.Path
                    {
                        Data = EmptySearchGeom,
                        Stroke = (SolidColorBrush)findResource("TextMuted"),
                        StrokeThickness = 1.6,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                TextBlock emptySearchTitle = new TextBlock
                {
                    Text = string.Format("No games matching \"{0}\"", searchQuery),
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (SolidColorBrush)findResource("TextPrimary"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 4)
                };
                TextBlock emptySearchDesc = new TextBlock
                {
                    Text = "Try another title or executable name, or clear the search filter.",
                    FontSize = 11.5,
                    Foreground = (SolidColorBrush)findResource("TextSecondary"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 12)
                };
                Button clearFilterBtn = new Button
                {
                    Content = "Clear Search",
                    Style = (Style)findResource("SecondaryBtn"),
                    FontSize = 11.5,
                    Padding = new Thickness(14, 6, 14, 6),
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                clearFilterBtn.Click += (s, e) => { if (onClearSearch != null) onClearSearch(); };

                emptyStack.Children.Add(iconBadge);
                emptyStack.Children.Add(emptySearchTitle);
                emptyStack.Children.Add(emptySearchDesc);
                emptyStack.Children.Add(clearFilterBtn);
            }
            else
            {
                Border iconBadge = new Border
                {
                    Width = 44,
                    Height = 44,
                    CornerRadius = new CornerRadius(22),
                    Background = (SolidColorBrush)findResource("BgSunken"),
                    BorderBrush = (SolidColorBrush)findResource("BorderSubtle"),
                    BorderThickness = new Thickness(1),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 10),
                    Child = new System.Windows.Shapes.Path
                    {
                        Data = EmptyGamepadGeom,
                        Stroke = (SolidColorBrush)findResource("TextMuted"),
                        StrokeThickness = 1.4,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                TextBlock emptyTitle = new TextBlock
                {
                    Text = "No Installed Games Detected",
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (SolidColorBrush)findResource("TextPrimary"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 4)
                };
                TextBlock emptyDesc = new TextBlock
                {
                    Text = "Scan running windows or add a custom game executable.",
                    FontSize = 11.5,
                    Foreground = (SolidColorBrush)findResource("TextSecondary"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 12)
                };
                StackPanel actionButtons = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                Button scanBtn = new Button
                {
                    Content = "Scan Running Windows",
                    Style = (Style)findResource("AccentBtn"),
                    FontSize = 11,
                    Padding = new Thickness(12, 6, 12, 6),
                    Margin = new Thickness(0, 0, 8, 0)
                };
                scanBtn.Click += (s, e) => { if (onScanRunning != null) onScanRunning(); };

                Button addBtn = new Button
                {
                    Content = "+ Add Executable (.exe)",
                    Style = (Style)findResource("SecondaryBtn"),
                    FontSize = 11,
                    Padding = new Thickness(12, 6, 12, 6)
                };
                addBtn.Click += (s, e) => { if (onAddCustom != null) onAddCustom(); };

                actionButtons.Children.Add(scanBtn);
                actionButtons.Children.Add(addBtn);

                emptyStack.Children.Add(iconBadge);
                emptyStack.Children.Add(emptyTitle);
                emptyStack.Children.Add(emptyDesc);
                emptyStack.Children.Add(actionButtons);
            }

            emptyCard.Child = emptyStack;
            return emptyCard;
        }
    }
}
