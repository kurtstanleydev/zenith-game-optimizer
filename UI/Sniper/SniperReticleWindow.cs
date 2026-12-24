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
    public class SniperReticleWindow
    {
        private static readonly SolidColorBrush TickBrush = SniperHudControls.Freeze(Color.FromArgb(200, 226, 232, 240));
        private static readonly SolidColorBrush MatchBrush = SniperHudControls.Freeze(Color.FromRgb(16, 185, 129));
        private static readonly SolidColorBrush IdleBrush = SniperHudControls.Freeze(Color.FromRgb(52, 211, 153));

        private Window _window;
        private bool _isLocked = true;
        private Ellipse _reticleRing;
        private Border _trackLockIndicator;
        private Color _lastReticleColor = Colors.Transparent;

        public Window Window { get { return _window; } }

        public void Initialize(bool isLocked)
        {
            _isLocked = isLocked;
            var sniper = RobloxBidSniperService.Instance;
            _window = new Window { Title = "Zenith Sensor Target Reticle", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true, ShowActivated = false, ShowInTaskbar = false, Width = 48, Height = 48, Cursor = Cursors.SizeAll };
            _window.Loaded += (s, e) =>
            {
                double sx, sy; SniperHudControls.GetDpi(_window, out sx, out sy);
                _window.Left = (sniper.SensorPosition.X / sx) - 24; _window.Top = (sniper.SensorPosition.Y / sy) - 24;
                SniperHudControls.ApplyOverlayStyle(_window, _isLocked);
            };

            var grid = new Grid { Width = 48, Height = 48, Background = SniperHudControls.HitSurface };
            _reticleRing = new Ellipse { Width = 32, Height = 32, Stroke = MatchBrush, StrokeThickness = 1.5, Fill = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            grid.Children.Add(_reticleRing);
            grid.Children.Add(new Line { X1 = 4, Y1 = 24, X2 = 8, Y2 = 24, Stroke = TickBrush, StrokeThickness = 1.5, IsHitTestVisible = false });
            grid.Children.Add(new Line { X1 = 40, Y1 = 24, X2 = 44, Y2 = 24, Stroke = TickBrush, StrokeThickness = 1.5, IsHitTestVisible = false });
            grid.Children.Add(new Line { X1 = 24, Y1 = 4, X2 = 24, Y2 = 8, Stroke = TickBrush, StrokeThickness = 1.5, IsHitTestVisible = false });
            grid.Children.Add(new Line { X1 = 24, Y1 = 40, X2 = 24, Y2 = 44, Stroke = TickBrush, StrokeThickness = 1.5, IsHitTestVisible = false });
            _trackLockIndicator = new Border { Width = 14, Height = 14, BorderBrush = SniperHudControls.Blue, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            grid.Children.Add(_trackLockIndicator);

            Action syncPos = () => { try { Point c = _window.PointToScreen(new Point(24, 24)); RobloxBidSniperService.Instance.SetSensorPosition((int)Math.Round(c.X), (int)Math.Round(c.Y)); } catch (Exception ex) { Debug.WriteLine(ex.Message); } };
            _window.LocationChanged += (s, e) => { if (!_isLocked && _window != null && _window.IsLoaded) syncPos(); };
            grid.MouseLeftButtonDown += (s, e) => { if (e.ChangedButton == MouseButton.Left && !_isLocked) { e.Handled = true; try { _window.DragMove(); syncPos(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } } };
            _window.Content = grid;
        }

        public void SetLockState(bool isLocked) { _isLocked = isLocked; SniperHudControls.ApplyOverlayStyle(_window, isLocked); }

        public void SetReticleColor(Color c)
        {
            if (_reticleRing == null || c == _lastReticleColor) return;
            _lastReticleColor = c;
            _reticleRing.Stroke = c == MatchBrush.Color ? MatchBrush : (c == IdleBrush.Color ? IdleBrush : SniperHudControls.Freeze(c));
        }

        public void UpdatePosition(int x, int y)
        {
            if (_window == null) return;
            double sx, sy; SniperHudControls.GetDpi(_window, out sx, out sy);
            _window.Left = (x / sx) - 24; _window.Top = (y / sy) - 24;
        }

        public void UpdateCorridorState(int trackX, int trackY, bool hasLock)
        {
            if (_trackLockIndicator == null) return;
            var sn = RobloxBidSniperService.Instance;
            if (hasLock && sn.DynamicTrackingEnabled) { _trackLockIndicator.Visibility = Visibility.Visible; _trackLockIndicator.Margin = new Thickness(Math.Max(-20, Math.Min(20, trackX - sn.SensorPosition.X)), 0, 0, 0); }
            else _trackLockIndicator.Visibility = Visibility.Collapsed;
        }

        public void Show() { if (_window != null) _window.Show(); }
        public void Hide() { if (_window != null) _window.Hide(); }
        public void Close() { if (_window != null) { try { _window.Close(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } _window = null; } }
    }
}
