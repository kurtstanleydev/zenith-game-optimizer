using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Ellipse = System.Windows.Shapes.Ellipse;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        private Button CreateToolButton(string label, Action onClick, bool isAccent = false, string tooltip = null, Func<bool> isInitiallyActive = null, Action onDeactivate = null)
        {
            var activeDot = new Ellipse { Width = 6, Height = 6, Fill = FrozenTheme.EmeraldBrush, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            var stack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(activeDot);
            stack.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });

            var btn = new Button
            {
                Content = stack, Style = (Style)FindResource("SecondaryBtn"), FontSize = 11.5, FontWeight = FontWeights.Medium,
                Padding = new Thickness(11, 6, 11, 6), Margin = new Thickness(0, 0, 8, 8), Cursor = Cursors.Hand
            };
            if (!string.IsNullOrEmpty(tooltip)) btn.ToolTip = tooltip;

            bool isActive = false;
            Action setInactive = () =>
            {
                activeDot.Visibility = Visibility.Collapsed;
                btn.ClearValue(Button.BackgroundProperty); btn.ClearValue(Button.ForegroundProperty); btn.ClearValue(Button.BorderBrushProperty);
                btn.BorderThickness = new Thickness(1); btn.FontWeight = FontWeights.Medium;
                isActive = false; _toolActiveStates[label] = false; SaveToolStates(); UpdateLatencyReductionBadge();
            };

            Action<bool> setActive = (persist) =>
            {
                activeDot.Visibility = Visibility.Visible;
                btn.Background = FrozenTheme.ActiveBtnBg; btn.BorderBrush = FrozenTheme.ActiveBtnBorder; btn.Foreground = FrozenTheme.ActiveBtnFg;
                btn.BorderThickness = new Thickness(1); btn.FontWeight = FontWeights.SemiBold;
                isActive = true; _toolActiveStates[label] = true; if (persist) SaveToolStates(); UpdateLatencyReductionBadge();
            };

            try
            {
                if ((_toolActiveStates.ContainsKey(label) && _toolActiveStates[label]) || (isInitiallyActive != null && isInitiallyActive()))
                    setActive(false);
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }

            btn.Click += (s, e) =>
            {
                try
                {
                    if (onDeactivate != null && isActive) { onDeactivate(); setInactive(); ShowNotificationBanner(label + ": Off", "warning"); return; }
                    if (onClick != null) onClick();
                    bool isOneShot = onDeactivate == null && (label.Contains("Trim") || label.Contains("Shrink") || label.Contains("Scan") || label.Contains("Verify") || label.Contains("Restore"));
                    if (!isOneShot) { setActive(true); ShowNotificationBanner(label + ": On", "emerald"); }
                    else ShowNotificationBanner(label + ": Applied", "emerald");
                }
                catch (Exception ex) { ShowNotificationBanner("Error: " + ex.Message, "danger"); }
            };
            return btn;
        }

        private void SaveToolStates()
        {
            try
            {
                if (_monitorService == null || _monitorService.Settings == null) return;
                _monitorService.Settings.ToolActiveStates = new Dictionary<string, bool>(_toolActiveStates);
                _monitorService.Settings.Save();
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
        }
    }
}
