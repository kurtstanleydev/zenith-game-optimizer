using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using ZenithOptimizer.Models;
using ZenithOptimizer.Services;
using ZenithOptimizer.UI.Sniper;

namespace ZenithOptimizer.UI
{
    public class RobloxSniperOverlay : IDisposable
    {
        private static RobloxSniperOverlay _instance;
        private static readonly object _syncRoot = new object();
        public static RobloxSniperOverlay Instance { get { if (_instance == null) lock (_syncRoot) { if (_instance == null) _instance = new RobloxSniperOverlay(); } return _instance; } }

        private readonly SniperHudWindow _hud = new SniperHudWindow();
        private readonly SniperReticleWindow _reticle = new SniperReticleWindow();
        private readonly SniperClickTargetWindow _clickTarget = new SniperClickTargetWindow();
        private bool _isReticleLocked = true, _isCompactMode, _areMarkersHidden = true, _isVisible, _isHooked;

        public bool IsVisible { get { return _isVisible; } }
        public bool IsReticleLocked { get { return _isReticleLocked; } }
        public bool IsCompactMode { get { return _isCompactMode; } }
        public bool AreMarkersHidden { get { return _areMarkersHidden; } }

        public RobloxSniperOverlay()
        {
            try { var s = OptimizationSettings.Load(); if (s != null) { _isCompactMode = s.SniperIsCompactMode; _areMarkersHidden = s.SniperMarkersHidden; } }
            catch (Exception ex) { Debug.WriteLine("[SniperOverlay] Load: " + ex.Message); }
        }

        public void Initialize() { if (Application.Current != null) Application.Current.Dispatcher.Invoke((Action)(() => { if (_hud.Window == null) InitializeWindows(); })); }
        public void ToggleMarkersLock() { SetMarkersClickThrough(!_isReticleLocked); }
        public void ToggleCompactMode() { SetCompactMode(!_isCompactMode); }
        public void ToggleMarkersVisibility() { SetMarkersVisibility(_areMarkersHidden); }
        public void Toggle() { if (_isVisible) Hide(); else Show(); }
        public void FlashActionText(string text, Color color) { if (Application.Current != null) Application.Current.Dispatcher.Invoke((Action)(() => _hud.FlashActionText(text, color))); }

        public void SetCompactMode(bool compact)
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.Invoke((Action)(() =>
            {
                _isCompactMode = compact; _hud.ApplyCompactModeLayout(_isCompactMode);
                try { var s = OptimizationSettings.Load(); if (s != null) { s.SniperIsCompactMode = _isCompactMode; s.Save(); } } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                FlashActionText(_isCompactMode ? "COMPACT HUD" : "EXPANDED HUD", Color.FromRgb(56, 189, 248));
            }));
        }

        public void SetMarkersVisibility(bool visible)
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.Invoke((Action)(() =>
            {
                _areMarkersHidden = !visible;
                if (_areMarkersHidden) { _reticle.Hide(); _clickTarget.Hide(); } else if (_isVisible) { _reticle.Show(); _clickTarget.Show(); }
                _hud.UpdateMarkersVisuals(_areMarkersHidden);
                try { var s = OptimizationSettings.Load(); if (s != null) { s.SniperMarkersHidden = _areMarkersHidden; s.Save(); } } catch (Exception ex) { Debug.WriteLine(ex.Message); }
                FlashActionText(_areMarkersHidden ? "RINGS HIDDEN" : "RINGS VISIBLE", Color.FromRgb(250, 204, 21));
            }));
        }

        public void Show()
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.Invoke((Action)(() =>
            {
                if (_hud.Window == null) InitializeWindows();
                _isVisible = true; _hud.Show();
                if (!_areMarkersHidden) { _reticle.Show(); _clickTarget.Show(); }
                SetEventsHooked(true);
                if (!RobloxBidSniperService.Instance.IsRunning) { string m; RobloxBidSniperService.Instance.Start(out m); }
            }));
        }

        public void Hide()
        {
            if (Application.Current == null) return;
            Application.Current.Dispatcher.Invoke((Action)(() =>
            {
                _isVisible = false; _hud.Hide(); _reticle.Hide(); _clickTarget.Hide();
                SetEventsHooked(false);
                if (RobloxBidSniperService.Instance.IsRunning) { string m; RobloxBidSniperService.Instance.Stop(out m); }
            }));
        }

        public void SetMarkersClickThrough(bool clickThrough)
        {
            _isReticleLocked = clickThrough;
            if (Application.Current == null) return;
            Application.Current.Dispatcher.Invoke((Action)(() =>
            {
                _hud.UpdateLockVisuals(_isReticleLocked); _reticle.SetLockState(_isReticleLocked); _clickTarget.SetLockState(_isReticleLocked);
                FlashActionText(_isReticleLocked ? "MARKERS LOCKED" : "REPOSITION ACTIVE", Color.FromRgb(250, 204, 21));
            }));
        }

        private void InitializeWindows()
        {
            _hud.Initialize(_isCompactMode, _isReticleLocked, _areMarkersHidden, ToggleMarkersLock, ToggleCompactMode, ToggleMarkersVisibility, Hide);
            _reticle.Initialize(_isReticleLocked); _clickTarget.Initialize(_isReticleLocked);
        }

        private void SetEventsHooked(bool hook)
        {
            if (_isHooked == hook) return;
            var sn = RobloxBidSniperService.Instance;
            if (hook)
            {
                sn.OnColorSampledEx += OnColorSampledEx; sn.OnSensorPositionChanged += OnSensorPositionChanged;
                sn.OnClickTargetChanged += OnClickTargetChanged; sn.OnTrackPositionChanged += OnTrackPositionChanged;
                sn.OnArmedChanged += OnArmedChanged; sn.OnSnipeFired += OnSnipeFired;
            }
            else
            {
                sn.OnColorSampledEx -= OnColorSampledEx; sn.OnSensorPositionChanged -= OnSensorPositionChanged;
                sn.OnClickTargetChanged -= OnClickTargetChanged; sn.OnTrackPositionChanged -= OnTrackPositionChanged;
                sn.OnArmedChanged -= OnArmedChanged; sn.OnSnipeFired -= OnSnipeFired;
            }
            _isHooked = hook;
        }

        private void OnArmedChanged(bool armed) { if (_isVisible && Application.Current != null) Application.Current.Dispatcher.InvokeAsync(() => _hud.FlashActionText(armed ? "SNIPER ARMED" : "SNIPER STOPPED", armed ? Color.FromRgb(52, 211, 153) : Color.FromRgb(239, 68, 68))); }
        private void OnSnipeFired(int x, int y, int n) { if (_isVisible && Application.Current != null) Application.Current.Dispatcher.InvokeAsync(() => _hud.FlashActionText(string.Format("SNIPED #{0} ({1}, {2})", n, x, y), Color.FromRgb(56, 189, 248))); }
        private void OnColorSampledEx(int r, int g, int b, bool match, string src) { if (_isVisible && Application.Current != null) Application.Current.Dispatcher.InvokeAsync(() => { _hud.UpdateTelemetry(r, g, b, match, src); _reticle.SetReticleColor(match ? Color.FromRgb(52, 211, 153) : Color.FromRgb(34, 197, 94)); }); }
        private void OnSensorPositionChanged(int x, int y) { if (Application.Current != null) Application.Current.Dispatcher.InvokeAsync(() => _reticle.UpdatePosition(x, y)); }
        private void OnClickTargetChanged(int? x, int? y) { if (Application.Current != null) Application.Current.Dispatcher.InvokeAsync(() => _clickTarget.UpdatePosition(x, y)); }
        private void OnTrackPositionChanged(int x, int y, bool hasLock) { if (Application.Current != null) Application.Current.Dispatcher.InvokeAsync(() => _reticle.UpdateCorridorState(x, y, hasLock)); }

        public void Dispose()
        {
            SetEventsHooked(false);
            if (Application.Current != null) Application.Current.Dispatcher.Invoke((Action)(() => { _hud.Close(); _reticle.Close(); _clickTarget.Close(); }));
        }
    }
}
