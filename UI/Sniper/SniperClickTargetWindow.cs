using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ZenithOptimizer.Services;

namespace ZenithOptimizer.UI.Sniper
{
    public class SniperClickTargetWindow
    {
        private static readonly SolidColorBrush RingFill = SniperHudControls.Freeze(Color.FromArgb(24, 59, 130, 246));
        private Window _window;
        private bool _isLocked = true;

        public Window Window { get { return _window; } }

        public void Initialize(bool isLocked)
        {
            _isLocked = isLocked;
            var sniper = RobloxBidSniperService.Instance;
            _window = new Window { Title = "Zenith Bid Button Click Target", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true, ShowActivated = false, ShowInTaskbar = false, Width = 36, Height = 36, Cursor = Cursors.Hand };
            _window.Loaded += (s, e) =>
            {
                double sx, sy; SniperHudControls.GetDpi(_window, out sx, out sy);
                int tx = sniper.CalibratedClickPosition.HasValue ? sniper.CalibratedClickPosition.Value.X : (int)(SystemParameters.PrimaryScreenWidth / 2);
                int ty = sniper.CalibratedClickPosition.HasValue ? sniper.CalibratedClickPosition.Value.Y : (int)(SystemParameters.PrimaryScreenHeight * 0.78);
                _window.Left = (tx / sx) - 18; _window.Top = (ty / sy) - 18;
                SniperHudControls.ApplyOverlayStyle(_window, _isLocked);
            };

            var grid = new Grid { Width = 36, Height = 36, Background = SniperHudControls.HitSurface };
            grid.Children.Add(new Ellipse { Width = 30, Height = 30, Stroke = SniperHudControls.Blue, StrokeThickness = 1.5, Fill = RingFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false });
            grid.Children.Add(new TextBlock { Text = "BID", FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = SniperHudControls.Blue, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false });

            Action syncPos = () => { try { Point c = _window.PointToScreen(new Point(18, 18)); RobloxBidSniperService.Instance.CalibrateTarget((int)Math.Round(c.X), (int)Math.Round(c.Y)); } catch (Exception ex) { Debug.WriteLine(ex.Message); } };
            _window.LocationChanged += (s, e) => { if (!_isLocked && _window != null && _window.IsLoaded) syncPos(); };
            grid.MouseLeftButtonDown += (s, e) => { if (e.ChangedButton == MouseButton.Left && !_isLocked) { e.Handled = true; try { _window.DragMove(); syncPos(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } } };
            _window.Content = grid;
        }

        public void SetLockState(bool isLocked) { _isLocked = isLocked; SniperHudControls.ApplyOverlayStyle(_window, isLocked); }

        public void UpdatePosition(int? targetX, int? targetY)
        {
            if (_window == null || !targetX.HasValue || !targetY.HasValue) return;
            double sx, sy; SniperHudControls.GetDpi(_window, out sx, out sy);
            _window.Left = (targetX.Value / sx) - 18; _window.Top = (targetY.Value / sy) - 18;
        }

        public void Show() { if (_window != null) _window.Show(); }
        public void Hide() { if (_window != null) _window.Hide(); }
        public void Close() { if (_window != null) { try { _window.Close(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } _window = null; } }
    }
}
