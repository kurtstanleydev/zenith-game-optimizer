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
    public static class GameMetricsDeckRenderer
    {
        private static readonly SolidColorBrush ReadyBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(20, 148, 163, 184)));
        private static readonly SolidColorBrush ReadyBorderBrush = Freeze(new SolidColorBrush(Color.FromArgb(55, 148, 163, 184)));
        private static readonly SolidColorBrush TimerBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(22, 245, 158, 11)));
        private static readonly SolidColorBrush TimerBorderBrush = Freeze(new SolidColorBrush(Color.FromArgb(65, 245, 158, 11)));
        private static readonly FontFamily MonoFont = new FontFamily("Consolas, Segoe UI");

        private static SolidColorBrush Freeze(SolidColorBrush b)
        {
            if (b.CanFreeze) b.Freeze();
            return b;
        }

        public static Border CreateMetricsMatrixHeader(Func<string, object> findResource)
        {
            Border header = new Border
            {
                Background = (Brush)findResource("BgSunken"),
                BorderBrush = (Brush)findResource("BorderSubtle"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 6)
            };

            Grid grid = BuildColumnGrid();
            Brush textMuted = (Brush)findResource("TextMuted");
            Action<string, int> addCol = (label, col) =>
            {
                TextBlock tb = new TextBlock
                {
                    Text = label,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = textMuted,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(tb, col);
                grid.Children.Add(tb);
            };

            addCol("TITLE", 0);
            addCol("STATUS", 1);
            addCol("PACING", 2);
            addCol("TIMER", 3);
            addCol("CATEGORY", 4);

            TextBlock actionTb = new TextBlock
            {
                Text = "ACTIONS",
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = textMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            Grid.SetColumn(actionTb, 5);
            grid.Children.Add(actionTb);

            header.Child = grid;
            return header;
        }

        private static Grid BuildColumnGrid()
        {
            Grid grid = new Grid { Background = Brushes.Transparent };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.9, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0.9, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            return grid;
        }

        public static Border CreateGameProfileMetricsRow(
            GameProfile profile,
            Func<string, object> findResource,
            Action<GameProfile> onSpotlight,
            Action<GameProfile> onToggleFavorite,
            Action<GameProfile, Button> onBoost,
            Func<GameProfile, Border> onBuildToolsPanel,
            Action<Border, GameProfile> onAttachDragDrop,
            Action<GameProfile> onRemoveCustom = null)
        {
            string monogram;
            Color unusedAccent;
            GameCardRenderer.GetGameBadgeInfo(profile.Name, out monogram, out unusedAccent);

            Brush bgCard = (Brush)findResource("BgCard");
            Brush bgCardHover = (Brush)findResource("BgCardHover");
            Brush bgSunken = (Brush)findResource("BgSunken");
            Brush borderCard = (Brush)findResource("BorderCard");
            Brush borderStrong = (Brush)findResource("BorderStrong");
            Brush borderSubtle = (Brush)findResource("BorderSubtle");
            Brush textPrimary = (Brush)findResource("TextPrimary");
            Brush textSecondary = (Brush)findResource("TextSecondary");
            Brush textMuted = (Brush)findResource("TextMuted");

            Border row = new Border
            {
                Background = bgCard,
                BorderBrush = profile.IsActive ? GameCardRenderer.ActiveAccentBrush : borderCard,
                BorderThickness = profile.IsActive ? new Thickness(3, 1, 1, 1) : new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 5),
                Cursor = Cursors.Hand
            };

            row.MouseEnter += (s, e) =>
            {
                row.Background = bgCardHover;
                if (!profile.IsActive) row.BorderBrush = borderStrong;
            };
            row.MouseLeave += (s, e) =>
            {
                row.Background = bgCard;
                row.BorderBrush = profile.IsActive ? GameCardRenderer.ActiveAccentBrush : borderCard;
            };

            StackPanel rowContainer = new StackPanel();
            Grid grid = BuildColumnGrid();

            StackPanel titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Border deckGrip = GameCardRenderer.CreateGripHandle(findResource);
            deckGrip.Height = 22;
            deckGrip.Margin = new Thickness(0, 0, 6, 0);
            titleStack.Children.Add(deckGrip);
            titleStack.Children.Add(GameCardRenderer.CreateFavoriteButton(profile, textMuted, onToggleFavorite));

            Border iconBadge = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(5),
                Background = bgSunken,
                BorderBrush = borderSubtle,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            if (profile.IconImage != null)
            {
                Image iconImg = new Image
                {
                    Source = profile.IconImage,
                    Width = 18,
                    Height = 18,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(iconImg, BitmapScalingMode.HighQuality);
                iconBadge.Child = iconImg;
            }
            else
            {
                iconBadge.Child = new TextBlock
                {
                    Text = monogram.Length > 2 ? monogram.Substring(0, 2) : monogram,
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = textPrimary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            titleStack.Children.Add(iconBadge);
            titleStack.Children.Add(new TextBlock
            {
                Text = profile.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = textPrimary,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(titleStack, 0);
            grid.Children.Add(titleStack);

            StackPanel statusContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (profile.IsActive)
            {
                statusContent.Children.Add(new Ellipse
                {
                    Width = 5,
                    Height = 5,
                    Fill = GameCardRenderer.ActiveAccentBrush,
                    Margin = new Thickness(0, 0, 4, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            statusContent.Children.Add(new TextBlock
            {
                Text = profile.IsActive ? "ACTIVE" : "READY",
                FontSize = 9,
                FontWeight = FontWeights.Bold,
                Foreground = profile.IsActive ? GameCardRenderer.ActiveAccentBrush : textSecondary
            });

            Border statusPill = new Border
            {
                Background = profile.IsActive ? GameCardRenderer.ActiveBgBrush : ReadyBgBrush,
                BorderBrush = profile.IsActive ? GameCardRenderer.ActiveBorderBrush : ReadyBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = statusContent
            };
            Grid.SetColumn(statusPill, 1);
            grid.Children.Add(statusPill);

            TextBlock fpsTxt = new TextBlock
            {
                Text = profile.TargetPacing ?? "Optimized",
                FontSize = 11,
                FontFamily = MonoFont,
                Foreground = textSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(fpsTxt, 2);
            grid.Children.Add(fpsTxt);

            Border timerPill = new Border
            {
                Background = TimerBgBrush,
                BorderBrush = TimerBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "0.500 ms",
                    FontSize = 9.5,
                    FontFamily = MonoFont,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = GameCardRenderer.FavoriteBrush
                }
            };
            Grid.SetColumn(timerPill, 3);
            grid.Children.Add(timerPill);

            TextBlock catTxt = new TextBlock
            {
                Text = profile.Category ?? "Game",
                FontSize = 11,
                Foreground = textSecondary,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(catTxt, 4);
            grid.Children.Add(catTxt);

            StackPanel btnPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button actionBtn = new Button
            {
                Content = profile.IsActive ? "Active" : "Boost",
                Style = (Style)findResource(profile.IsActive ? "SecondaryBtn" : "AccentBtn"),
                Padding = new Thickness(11, 4, 11, 4),
                FontSize = 11,
                Margin = new Thickness(0, 0, 6, 0),
                Tag = profile
            };
            if (profile.IsActive)
            {
                actionBtn.Background = GameCardRenderer.ActiveBgBrush;
                actionBtn.BorderBrush = GameCardRenderer.ActiveAccentBrush;
                actionBtn.Foreground = GameCardRenderer.ActiveAccentBrush;
            }
            actionBtn.Click += (s, e) =>
            {
                e.Handled = true;
                if (onBoost != null) onBoost(profile, actionBtn);
            };
            btnPanel.Children.Add(actionBtn);

            Border toolsPanel = null;
            bool isExpanded = false;
            TextBlock toolsBtnText = new TextBlock { Text = "Tools", VerticalAlignment = VerticalAlignment.Center };
            VectorPath toolsChevron = new VectorPath
            {
                Data = GameCardRenderer.ChevronDownGeom,
                Stroke = textSecondary,
                StrokeThickness = 1.4,
                Width = 8,
                Height = 6,
                Margin = new Thickness(5, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel toolsBtnContent = new StackPanel { Orientation = Orientation.Horizontal };
            toolsBtnContent.Children.Add(toolsBtnText);
            toolsBtnContent.Children.Add(toolsChevron);

            Button toolsToggleBtn = new Button
            {
                Content = toolsBtnContent,
                Style = (Style)findResource("SecondaryBtn"),
                FontSize = 11,
                Padding = new Thickness(9, 4, 9, 4)
            };

            Action toggleTools = () =>
            {
                if (toolsPanel == null)
                {
                    if (onBuildToolsPanel != null) toolsPanel = onBuildToolsPanel(profile);
                    if (toolsPanel == null) return;
                    toolsPanel.Tag = "ToolsPanel";
                    toolsPanel.Opacity = 0.0;
                    toolsPanel.MaxHeight = 0;
                    toolsPanel.Visibility = Visibility.Visible;
                    rowContainer.Children.Add(toolsPanel);
                    GameCardRenderer.ExpandToolsPanel(toolsPanel, toolsBtnText, toolsChevron, ref isExpanded);
                    return;
                }
                if (isExpanded) GameCardRenderer.CollapseToolsPanel(toolsPanel, toolsBtnText, toolsChevron, ref isExpanded);
                else GameCardRenderer.ExpandToolsPanel(toolsPanel, toolsBtnText, toolsChevron, ref isExpanded);
            };

            toolsToggleBtn.Click += (s, e) =>
            {
                e.Handled = true;
                toggleTools();
            };
            btnPanel.Children.Add(toolsToggleBtn);

            if (profile.IsCustom && onRemoveCustom != null)
            {
                Button rmBtn = GameCardRenderer.CreateRemoveCustomButton(profile, findResource, textMuted, onRemoveCustom);
                rmBtn.Width = 24;
                rmBtn.Height = 24;
                btnPanel.Children.Add(rmBtn);
            }

            Grid.SetColumn(btnPanel, 5);
            grid.Children.Add(btnPanel);
            grid.MouseLeftButtonUp += (s, e) => { toggleTools(); };

            rowContainer.Children.Add(grid);
            row.Child = rowContainer;

            if (onAttachDragDrop != null) onAttachDragDrop(row, profile);
            return row;
        }
    }
}
