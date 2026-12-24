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
        private static readonly CubicEase EaseOut = CreateEase(EasingMode.EaseOut), EaseIn = CreateEase(EasingMode.EaseIn);

        private static SolidColorBrush Freeze(SolidColorBrush b) { if (b.CanFreeze) b.Freeze(); return b; }
        internal static Geometry FreezeGeom(Geometry g) { if (g != null && g.CanFreeze) g.Freeze(); return g; }
        private static CubicEase CreateEase(EasingMode m) { var e = new CubicEase { EasingMode = m }; if (e.CanFreeze) e.Freeze(); return e; }

        internal static Border CreateGameIconBadge(GameProfile profile, string monogram, double boxSize, double imgSize, double fontSize, double cornerRadius, Thickness margin, Brush bgSunken, Brush borderSubtle, Brush textPrimary)
        {
            UIElement child;
            if (profile.IconImage != null)
            {
                var img = new Image { Source = profile.IconImage, Width = imgSize, Height = imgSize, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                child = img;
            }
            else
            {
                child = new TextBlock { Text = monogram, FontSize = fontSize, FontWeight = FontWeights.Bold, Foreground = textPrimary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            }
            return new Border { Width = boxSize, Height = boxSize, CornerRadius = new CornerRadius(cornerRadius), Background = bgSunken, BorderBrush = borderSubtle, BorderThickness = new Thickness(1), Margin = margin, VerticalAlignment = VerticalAlignment.Center, Child = child };
        }

        internal static Button CreateBoostButton(GameProfile profile, Func<string, object> findResource, string idleLabel, Thickness pad, double fontSize, Thickness margin, Action<GameProfile, Button> onBoost)
        {
            var btn = new Button
            {
                Content = profile.IsActive ? "Active" : idleLabel,
                Style = (Style)findResource(profile.IsActive ? "SecondaryBtn" : "AccentBtn"),
                Padding = pad, FontSize = fontSize, Margin = margin, Tag = profile
            };
            if (profile.IsActive) { btn.Background = ActiveBgBrush; btn.BorderBrush = ActiveAccentBrush; btn.Foreground = ActiveAccentBrush; }
            btn.Click += (s, e) => { e.Handled = true; if (onBoost != null) onBoost(profile, btn); };
            return btn;
        }

        internal static Button CreateToolsToggleButton(GameProfile profile, StackPanel container, Func<string, object> findResource, Brush textSecondary, double fontSize, Thickness pad, Func<GameProfile, Border> onBuildToolsPanel, out Action toggleTools)
        {
            Border toolsPanel = null;
            bool isExpanded = false;
            var label = new TextBlock { Text = "Tools", VerticalAlignment = VerticalAlignment.Center };
            var chevron = new VectorPath { Data = ChevronDownGeom, Stroke = textSecondary, StrokeThickness = 1.4, Width = 8, Height = 6, Margin = new Thickness(5, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(label); content.Children.Add(chevron);

            Action toggle = () =>
            {
                if (toolsPanel == null)
                {
                    if (onBuildToolsPanel != null) toolsPanel = onBuildToolsPanel(profile);
                    if (toolsPanel == null) return;
                    toolsPanel.Tag = "ToolsPanel"; toolsPanel.Opacity = 0.0; toolsPanel.MaxHeight = 0; toolsPanel.Visibility = Visibility.Visible;
                    container.Children.Add(toolsPanel);
                    ExpandToolsPanel(toolsPanel, label, chevron, ref isExpanded);
                    return;
                }
                if (isExpanded) CollapseToolsPanel(toolsPanel, label, chevron, ref isExpanded);
                else ExpandToolsPanel(toolsPanel, label, chevron, ref isExpanded);
            };
            toggleTools = toggle;
            var btn = new Button { Content = content, Style = (Style)findResource("SecondaryBtn"), FontSize = fontSize, Padding = pad };
            btn.Click += (s, e) => { e.Handled = true; toggle(); };
            return btn;
        }

        internal static void AttachHoverStyle(Border container, GameProfile profile, Brush bgCard, Brush bgHover, Brush borderCard, Brush borderStrong)
        {
            container.MouseEnter += (s, e) => { container.Background = bgHover; if (!profile.IsActive) container.BorderBrush = borderStrong; };
            container.MouseLeave += (s, e) => { container.Background = bgCard; container.BorderBrush = profile.IsActive ? ActiveAccentBrush : borderCard; };
        }

        public static Border CreateGameProfileCard(GameProfile profile, Func<string, object> findResource, Action<GameProfile> onSpotlight, Action<GameProfile> onToggleFavorite, Action<GameProfile, Button> onBoost, Func<GameProfile, Border> onBuildToolsPanel, Action<Border, GameProfile> onAttachDragDrop, Action<GameProfile> onRemoveCustom = null)
        {
            string monogram; Color unused;
            GetGameBadgeInfo(profile.Name, out monogram, out unused);

            Brush bgCard = (Brush)findResource("BgCard"), bgHover = (Brush)findResource("BgCardHover"), bgSunken = (Brush)findResource("BgSunken");
            Brush borderCard = (Brush)findResource("BorderCard"), borderStrong = (Brush)findResource("BorderStrong"), borderSubtle = (Brush)findResource("BorderSubtle");
            Brush textPrimary = (Brush)findResource("TextPrimary"), textSecondary = (Brush)findResource("TextSecondary"), textMuted = (Brush)findResource("TextMuted");

            var card = new Border
            {
                Background = bgCard, BorderBrush = profile.IsActive ? ActiveAccentBrush : borderCard,
                BorderThickness = profile.IsActive ? new Thickness(3, 1, 1, 1) : new Thickness(1),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 12, 16, 12), Margin = new Thickness(0, 0, 0, 8), Cursor = Cursors.Hand
            };
            AttachHoverStyle(card, profile, bgCard, bgHover, borderCard, borderStrong);

            var iconBadge = CreateGameIconBadge(profile, monogram, 40, 28, 11, 8, new Thickness(0, 0, 12, 0), bgSunken, borderSubtle, textPrimary);

            var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 3) };
            titleRow.Children.Add(CreateFavoriteButton(profile, textMuted, onToggleFavorite));
            titleRow.Children.Add(new TextBlock { Text = profile.Name, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = textPrimary, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            if (profile.IsActive)
            {
                var bc = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                bc.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = ActiveAccentBrush, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
                bc.Children.Add(new TextBlock { Text = "ACTIVE", FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = ActiveAccentBrush, VerticalAlignment = VerticalAlignment.Center });
                titleRow.Children.Add(new Border { Background = ActiveBgBrush, BorderBrush = ActiveBorderBrush, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(6, 1.5, 6, 1.5), VerticalAlignment = VerticalAlignment.Center, Child = bc });
            }

            var textPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textPanel.Children.Add(titleRow);
            textPanel.Children.Add(new TextBlock { Text = string.Format("{0}.exe · {1} · {2}", profile.PrimaryProcessName, profile.TargetPacing, profile.Category), FontSize = 11.5, Foreground = textSecondary, TextTrimming = TextTrimming.CharacterEllipsis });

            var cardContainer = new StackPanel();
            Action toggleTools;
            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
            btnPanel.Children.Add(CreateBoostButton(profile, findResource, "Launch & Boost", new Thickness(13, 6, 13, 6), 11.5, new Thickness(0, 0, 8, 0), onBoost));
            btnPanel.Children.Add(CreateToolsToggleButton(profile, cardContainer, findResource, textSecondary, 11.5, new Thickness(11, 6, 11, 6), onBuildToolsPanel, out toggleTools));
            if (profile.IsCustom && onRemoveCustom != null) btnPanel.Children.Add(CreateRemoveCustomButton(profile, findResource, textMuted, onRemoveCustom));

            var grip = CreateGripHandle(findResource);
            var headerGrid = new Grid { Background = Brushes.Transparent };
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(grip, 0); Grid.SetColumn(iconBadge, 1); Grid.SetColumn(textPanel, 2); Grid.SetColumn(btnPanel, 3);
            headerGrid.Children.Add(grip); headerGrid.Children.Add(iconBadge); headerGrid.Children.Add(textPanel); headerGrid.Children.Add(btnPanel);
            headerGrid.MouseLeftButtonUp += (s, e) => toggleTools();

            cardContainer.Children.Add(headerGrid);
            card.Child = cardContainer;
            if (onAttachDragDrop != null) onAttachDragDrop(card, profile);
            return card;
        }

        internal static void ExpandToolsPanel(Border toolsPanel, TextBlock label, VectorPath chevron, ref bool isExpanded)
        {
            isExpanded = true; label.Text = "Hide"; chevron.Data = ChevronUpGeom; toolsPanel.Visibility = Visibility.Visible;
            toolsPanel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double targetH = Math.Max(100, toolsPanel.DesiredSize.Height);
            var hAnim = new DoubleAnimation(0.0, targetH, new Duration(TimeSpan.FromMilliseconds(200))) { EasingFunction = EaseOut };
            hAnim.Completed += (s, e) => toolsPanel.MaxHeight = double.PositiveInfinity;
            toolsPanel.BeginAnimation(FrameworkElement.MaxHeightProperty, hAnim);
            toolsPanel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromMilliseconds(160))) { EasingFunction = EaseOut });
        }

        internal static void CollapseToolsPanel(Border toolsPanel, TextBlock label, VectorPath chevron, ref bool isExpanded)
        {
            isExpanded = false; label.Text = "Tools"; chevron.Data = ChevronDownGeom;
            double curH = toolsPanel.ActualHeight > 0 ? toolsPanel.ActualHeight : 140;
            toolsPanel.MaxHeight = curH;
            var hAnim = new DoubleAnimation(curH, 0.0, new Duration(TimeSpan.FromMilliseconds(180))) { EasingFunction = EaseIn };
            hAnim.Completed += (s, e) => { if (label.Text == "Tools") toolsPanel.Visibility = Visibility.Collapsed; };
            toolsPanel.BeginAnimation(FrameworkElement.MaxHeightProperty, hAnim);
            toolsPanel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(toolsPanel.Opacity, 0.0, new Duration(TimeSpan.FromMilliseconds(140))) { EasingFunction = EaseIn });
        }
    }
}
