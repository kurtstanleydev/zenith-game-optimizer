using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Ellipse = System.Windows.Shapes.Ellipse;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private static TextBlock CreateSectionHeader(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = FrozenTheme.TextMuted,
                Margin = new Thickness(0, 10, 0, 6),
                Tag = "SectionHeader"
            };
        }

        private Button CreateToolButton(
            string label,
            Action onClick,
            bool isAccent = false,
            string tooltip = null,
            Func<bool> isInitiallyActive = null,
            Action onDeactivate = null)
        {
            Ellipse activeDot = new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = FrozenTheme.EmeraldBrush,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            TextBlock labelTxt = new TextBlock
            {
                Text = label,
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel contentStack = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            contentStack.Children.Add(activeDot);
            contentStack.Children.Add(labelTxt);

            var btn = new Button
            {
                Content = contentStack,
                Style = (Style)FindResource("SecondaryBtn"),
                FontSize = 11.5,
                FontWeight = FontWeights.Medium,
                Padding = new Thickness(11, 6, 11, 6),
                Margin = new Thickness(0, 0, 8, 8),
                Cursor = Cursors.Hand
            };

            if (!string.IsNullOrEmpty(tooltip))
            {
                btn.ToolTip = tooltip;
            }

            bool isActive = false;

            Action applyInactiveVisuals = () =>
            {
                activeDot.Visibility = Visibility.Collapsed;
                btn.ClearValue(Button.BackgroundProperty);
                btn.ClearValue(Button.ForegroundProperty);
                btn.ClearValue(Button.BorderBrushProperty);
                btn.BorderThickness = new Thickness(1);
                btn.FontWeight = FontWeights.Medium;
                isActive = false;
                _toolActiveStates[label] = false;
                SaveToolStates();
                UpdateLatencyReductionBadge();
            };

            Action<bool> applyActiveVisuals = (persist) =>
            {
                activeDot.Visibility = Visibility.Visible;
                btn.Background = FrozenTheme.ActiveBtnBg;
                btn.BorderBrush = FrozenTheme.ActiveBtnBorder;
                btn.BorderThickness = new Thickness(1);
                btn.Foreground = FrozenTheme.ActiveBtnFg;
                btn.FontWeight = FontWeights.SemiBold;
                isActive = true;
                _toolActiveStates[label] = true;
                if (persist) SaveToolStates();
                UpdateLatencyReductionBadge();
            };

            try
            {
                if (_toolActiveStates.ContainsKey(label) && _toolActiveStates[label])
                {
                    applyActiveVisuals(false);
                }
                else if (isInitiallyActive != null && isInitiallyActive())
                {
                    applyActiveVisuals(false);
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }

            btn.Click += (s, e) =>
            {
                try
                {
                    if (onDeactivate != null && isActive)
                    {
                        onDeactivate();
                        applyInactiveVisuals();
                        ShowNotificationBanner(string.Format("{0}: Off", label), "warning");
                        return;
                    }

                    if (onClick != null)
                    {
                        onClick();
                    }

                    if (onDeactivate != null)
                    {
                        applyActiveVisuals(true);
                        ShowNotificationBanner(string.Format("{0}: On", label), "emerald");
                    }
                    else
                    {
                        bool isOneShot = label.Contains("Trim") || label.Contains("Shrink") || label.Contains("Scan") || label.Contains("Verify") || label.Contains("Restore");
                        if (!isOneShot)
                        {
                            applyActiveVisuals(true);
                            ShowNotificationBanner(string.Format("{0}: On", label), "emerald");
                        }
                        else
                        {
                            ShowNotificationBanner(string.Format("{0}: Applied", label), "emerald");
                        }
                    }
                }
                catch (Exception ex)
                {
                    ShowNotificationBanner("Error: " + ex.Message, "danger");
                }
            };

            return btn;
        }

        private void SaveToolStates()
        {
            try
            {
                if (_monitorService != null && _monitorService.Settings != null)
                {
                    _monitorService.Settings.ToolActiveStates = new Dictionary<string, bool>(_toolActiveStates);
                    _monitorService.Settings.Save();
                }
            }
            catch (Exception exDiag) { System.Diagnostics.Debug.WriteLine(exDiag.Message); }
        }
    }
}
