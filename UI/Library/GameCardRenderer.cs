using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using ZenithOptimizer.Models;
using Ellipse = System.Windows.Shapes.Ellipse;
using VectorPath = System.Windows.Shapes.Path;

namespace ZenithOptimizer.UI.Library
{
    public static partial class GameCardRenderer
    {
        internal static readonly SolidColorBrush ActiveAccentBrush = Freeze(new SolidColorBrush(Color.FromRgb(16, 185, 129)));
        internal static readonly SolidColorBrush ActiveBgBrush = Freeze(new SolidColorBrush(Color.FromArgb(24, 16, 185, 129)));
        internal static readonly SolidColorBrush ActiveBorderBrush = Freeze(new SolidColorBrush(Color.FromArgb(90, 16, 185, 129)));
        internal static readonly SolidColorBrush FavoriteBrush = Freeze(new SolidColorBrush(Color.FromRgb(245, 158, 11)));
        internal static readonly SolidColorBrush CrimsonBrush = Freeze(new SolidColorBrush(Color.FromRgb(239, 68, 68)));
        internal static readonly Geometry ChevronDownGeom = FreezeGeom(Geometry.Parse("M 0,1 L 4,5 L 8,1"));
        internal static readonly Geometry ChevronUpGeom = FreezeGeom(Geometry.Parse("M 0,5 L 4,1 L 8,5"));
        internal static readonly Geometry StarGeom = FreezeGeom(Geometry.Parse("M 6,0.6 L 7.65,4.0 L 11.4,4.55 L 8.7,7.2 L 9.35,10.95 L 6,9.15 L 2.65,10.95 L 3.3,7.2 L 0.6,4.55 L 4.35,4.0 Z"));
        internal static readonly Geometry RemoveCrossGeom = FreezeGeom(Geometry.Parse("M 1,1 L 8,8 M 8,1 L 1,8"));

        private static SolidColorBrush Freeze(SolidColorBrush b)
        {
            if (b.CanFreeze) b.Freeze();
            return b;
        }

        internal static Geometry FreezeGeom(Geometry g)
        {
            if (g != null && g.CanFreeze) g.Freeze();
            return g;
        }

        public static Border CreateGameProfileCard(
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
            GetGameBadgeInfo(profile.Name, out monogram, out unusedAccent);

            Brush bgCard = (Brush)findResource("BgCard");
            Brush bgCardHover = (Brush)findResource("BgCardHover");
            Brush bgSunken = (Brush)findResource("BgSunken");
            Brush borderCard = (Brush)findResource("BorderCard");
            Brush borderStrong = (Brush)findResource("BorderStrong");
            Brush borderSubtle = (Brush)findResource("BorderSubtle");
            Brush textPrimary = (Brush)findResource("TextPrimary");
            Brush textSecondary = (Brush)findResource("TextSecondary");
            Brush textMuted = (Brush)findResource("TextMuted");

            Border card = new Border
            {
                Background = bgCard,
                BorderBrush = profile.IsActive ? ActiveAccentBrush : borderCard,
                BorderThickness = profile.IsActive ? new Thickness(3, 1, 1, 1) : new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(14, 12, 16, 12),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand
            };

            card.MouseEnter += (s, e) =>
            {
                card.Background = bgCardHover;
                if (!profile.IsActive) card.BorderBrush = borderStrong;
            };
            card.MouseLeave += (s, e) =>
            {
                card.Background = bgCard;
                card.BorderBrush = profile.IsActive ? ActiveAccentBrush : borderCard;
            };

            Border iconBadge = new Border
            {
                Width = 40,
                Height = 40,
                CornerRadius = new CornerRadius(8),
                Background = bgSunken,
                BorderBrush = borderSubtle,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };

            if (profile.IconImage != null)
            {
                Image iconImg = new Image
                {
                    Source = profile.IconImage,
                    Width = 28,
                    Height = 28,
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
                    Text = monogram,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Foreground = textPrimary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }

            StackPanel textPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 3) };

            titleRow.Children.Add(CreateFavoriteButton(profile, textMuted, onToggleFavorite));
            titleRow.Children.Add(new TextBlock
            {
                Text = profile.Name,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = textPrimary,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            });

            if (profile.IsActive)
            {
                StackPanel badgeContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                badgeContent.Children.Add(new Ellipse
                {
                    Width = 5,
                    Height = 5,
                    Fill = ActiveAccentBrush,
                    Margin = new Thickness(0, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center
                });
                badgeContent.Children.Add(new TextBlock
                {
                    Text = "ACTIVE",
                    FontSize = 9.5,
                    FontWeight = FontWeights.Bold,
                    Foreground = ActiveAccentBrush,
                    VerticalAlignment = VerticalAlignment.Center
                });
                titleRow.Children.Add(new Border
                {
                    Background = ActiveBgBrush,
                    BorderBrush = ActiveBorderBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 1.5, 6, 1.5),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = badgeContent
                });
            }

            textPanel.Children.Add(titleRow);
            textPanel.Children.Add(new TextBlock
            {
                Text = string.Format("{0}.exe · {1} · {2}", profile.PrimaryProcessName, profile.TargetPacing, profile.Category),
                FontSize = 11.5,
                Foreground = textSecondary,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            StackPanel btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            };

            Button actionBtn = new Button
            {
                Content = profile.IsActive ? "Active" : "Launch & Boost",
                Style = (Style)findResource(profile.IsActive ? "SecondaryBtn" : "AccentBtn"),
                Padding = new Thickness(13, 6, 13, 6),
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 8, 0),
                Tag = profile
            };
            if (profile.IsActive)
            {
                actionBtn.Background = ActiveBgBrush;
                actionBtn.BorderBrush = ActiveAccentBrush;
                actionBtn.Foreground = ActiveAccentBrush;
            }
            actionBtn.Click += (s, e) =>
            {
                e.Handled = true;
                if (onBoost != null) onBoost(profile, actionBtn);
            };
            btnPanel.Children.Add(actionBtn);

            Border toolsPanel = null;
            bool isExpanded = false;
            StackPanel cardContainer = new StackPanel();

            TextBlock toolsBtnText = new TextBlock { Text = "Tools", VerticalAlignment = VerticalAlignment.Center };
            VectorPath toolsChevron = new VectorPath
            {
                Data = ChevronDownGeom,
                Stroke = textSecondary,
                StrokeThickness = 1.4,
                Width = 8,
                Height = 6,
                Margin = new Thickness(6, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel toolsBtnContent = new StackPanel { Orientation = Orientation.Horizontal };
            toolsBtnContent.Children.Add(toolsBtnText);
            toolsBtnContent.Children.Add(toolsChevron);

            Button toolsToggleBtn = new Button
            {
                Content = toolsBtnContent,
                Style = (Style)findResource("SecondaryBtn"),
                FontSize = 11.5,
                Padding = new Thickness(11, 6, 11, 6)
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
                    cardContainer.Children.Add(toolsPanel);
                    ExpandToolsPanel(toolsPanel, toolsBtnText, toolsChevron, ref isExpanded);
                    return;
                }

                if (isExpanded) CollapseToolsPanel(toolsPanel, toolsBtnText, toolsChevron, ref isExpanded);
                else ExpandToolsPanel(toolsPanel, toolsBtnText, toolsChevron, ref isExpanded);
            };

            toolsToggleBtn.Click += (s, e) =>
            {
                e.Handled = true;
                toggleTools();
            };
            btnPanel.Children.Add(toolsToggleBtn);

            if (profile.IsCustom && onRemoveCustom != null)
            {
                btnPanel.Children.Add(CreateRemoveCustomButton(profile, findResource, textMuted, onRemoveCustom));
            }

            Border gripHandle = CreateGripHandle(findResource);

            Grid headerGrid = new Grid { Background = Brushes.Transparent };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid.SetColumn(gripHandle, 0);
            Grid.SetColumn(iconBadge, 1);
            Grid.SetColumn(textPanel, 2);
            Grid.SetColumn(btnPanel, 3);

            headerGrid.Children.Add(gripHandle);
            headerGrid.Children.Add(iconBadge);
            headerGrid.Children.Add(textPanel);
            headerGrid.Children.Add(btnPanel);

            headerGrid.MouseLeftButtonUp += (s, e) => { toggleTools(); };

            cardContainer.Children.Add(headerGrid);
            card.Child = cardContainer;
            if (onAttachDragDrop != null) onAttachDragDrop(card, profile);
            return card;
        }

        internal static void ExpandToolsPanel(Border toolsPanel, TextBlock label, VectorPath chevron, ref bool isExpanded)
        {
            isExpanded = true;
            label.Text = "Hide";
            chevron.Data = ChevronUpGeom;
            toolsPanel.Visibility = Visibility.Visible;
            toolsPanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double targetHeight = Math.Max(100, toolsPanel.DesiredSize.Height);

            var openHeightAnim = new DoubleAnimation(0.0, targetHeight, new Duration(TimeSpan.FromMilliseconds(200)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            var openFadeAnim = new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(160)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            openHeightAnim.Completed += (s, e) => { toolsPanel.MaxHeight = double.PositiveInfinity; };
            toolsPanel.BeginAnimation(FrameworkElement.MaxHeightProperty, openHeightAnim);
            toolsPanel.BeginAnimation(UIElement.OpacityProperty, openFadeAnim);
        }

        internal static void CollapseToolsPanel(Border toolsPanel, TextBlock label, VectorPath chevron, ref bool isExpanded)
        {
            isExpanded = false;
            label.Text = "Tools";
            chevron.Data = ChevronDownGeom;
            double currentH = toolsPanel.ActualHeight > 0 ? toolsPanel.ActualHeight : 140;
            toolsPanel.MaxHeight = currentH;

            var closeHeightAnim = new DoubleAnimation(currentH, 0.0, new Duration(TimeSpan.FromMilliseconds(180)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            var closeFadeAnim = new DoubleAnimation(toolsPanel.Opacity, 0.0, new Duration(TimeSpan.FromMilliseconds(140)))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            closeHeightAnim.Completed += (s, e) =>
            {
                if (label.Text == "Tools") toolsPanel.Visibility = Visibility.Collapsed;
            };
            toolsPanel.BeginAnimation(FrameworkElement.MaxHeightProperty, closeHeightAnim);
            toolsPanel.BeginAnimation(UIElement.OpacityProperty, closeFadeAnim);
        }
    }
}
