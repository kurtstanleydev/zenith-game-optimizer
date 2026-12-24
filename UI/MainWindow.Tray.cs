using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using ZenithOptimizer.Services;

namespace ZenithOptimizer
{
    public partial class MainWindow : Window
    {
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        private const int SW_SHOW = 5, SW_RESTORE = 9;

        private void InitializeTrayIcon()
        {
            try
            {
                _notifyIcon = new System.Windows.Forms.NotifyIcon { Text = "Zenith Game Optimizer " + AppVersion, Icon = GenerateTrayIcon(), Visible = true };
                var menu = new System.Windows.Forms.ContextMenu();
                menu.MenuItems.Add(new System.Windows.Forms.MenuItem("Open Dashboard", (s, e) => RestoreFromTray()) { DefaultItem = true });

                menu.MenuItems.Add(new System.Windows.Forms.MenuItem("Boost PC for Gaming Now", (s, e) =>
                {
                    long freed; string msg; _monitorService.EngageManualBoost(out freed, out msg);
                    double mb = Math.Round((double)freed / (1024 * 1024), 1);
                    Dispatcher.BeginInvoke(new Action(SyncActionButtonVisuals));
                    _notifyIcon.ShowBalloonTip(1500, "Zenith", string.Format("Gaming Mode Active · 0.5ms Timer · {0}", mb > 0 ? ("Freed " + mb.ToString("0.0") + " MB") : "Memory optimal"), System.Windows.Forms.ToolTipIcon.Info);
                }));

                menu.MenuItems.Add(new System.Windows.Forms.MenuItem("Trim Background RAM", (s, e) =>
                {
                    double mb = Math.Round((double)_monitorService.MemoryService.PurgeSafeBackgroundMemory() / (1024 * 1024), 1);
                    _notifyIcon.ShowBalloonTip(1500, "Zenith Memory Trim", string.Format("Reclaimed {0:0.0} MB from idle background apps.", mb), System.Windows.Forms.ToolTipIcon.Info);
                }));

                _trayCoolerMenuItem = new System.Windows.Forms.MenuItem("Laptop Thermal Guard & Active Cooler", (s, e) =>
                {
                    bool en = !_monitorService.Settings.EnableLaptopThermalGuard;
                    _monitorService.Settings.EnableLaptopThermalGuard = en; _monitorService.Settings.Save();
                    string cMsg;
                    if (en) _monitorService.PowerService.EnableLaptopThermalGuard(out cMsg);
                    else _monitorService.PowerService.RestoreLaptopThermalGuard(out cMsg);
                    _notifyIcon.ShowBalloonTip(1500, "Zenith Thermal Guard", en ? "Active Fan Cooler & 99% Ceiling Engaged." : "Standard Thermal Profile Restored.", System.Windows.Forms.ToolTipIcon.Info);
                    Dispatcher.BeginInvoke(new Action(() => { SetThermalGuardToggleVisual(en); SyncActionButtonVisuals(); }));
                    Log(cMsg);
                }) { Checked = _monitorService.Settings.EnableLaptopThermalGuard };
                menu.MenuItems.Add(_trayCoolerMenuItem);

                menu.MenuItems.Add(new System.Windows.Forms.MenuItem("Instant Laptop Cooldown (80% Cap)", (s, e) =>
                {
                    string cMsg; _monitorService.PowerService.EngageInstantCooldown(out cMsg);
                    double mb = Math.Round((double)_monitorService.MemoryService.PurgeSafeBackgroundMemory() / (1024 * 1024), 1);
                    _monitorService.Settings.EnableLaptopThermalGuard = true; _monitorService.Settings.Save();
                    Dispatcher.BeginInvoke(new Action(() => { SetThermalGuardToggleVisual(true); SyncActionButtonVisuals(); }));
                    _notifyIcon.ShowBalloonTip(1500, "Zenith Laptop Cooldown", string.Format("Cooldown active (80% cap). Freed {0:0.0} MB RAM.", mb), System.Windows.Forms.ToolTipIcon.Info);
                    Log(cMsg);
                }));

                menu.MenuItems.Add(new System.Windows.Forms.MenuItem("Restore Windows Defaults", (s, e) =>
                {
                    _monitorService.RestoreAllDefaults();
                    Dispatcher.BeginInvoke(new Action(() => { UpdateInitialStates(); ResetActionButtonsAndToolVisuals(); }));
                    _notifyIcon.ShowBalloonTip(1500, "Zenith", "All settings restored to Windows defaults.", System.Windows.Forms.ToolTipIcon.Info);
                }));

                var presetMenu = new System.Windows.Forms.MenuItem("Quick-Arm Gaming Suites");
                foreach (var suite in new[] { new[] { "Roblox Zero-Drawback Suite", "roblox" }, new[] { "Valorant Vanguard-Safe Suite", "valorant" }, new[] { "League of Legends Suite", "league" }, new[] { "BlueStacks / MLBB Suite", "bluestacks" }, new[] { "Tekken Frame Pacing Suite", "tekken" }, new[] { "Wuthering Waves UE4 Suite", "wuwa" } })
                {
                    string label = suite[0], id = suite[1];
                    presetMenu.MenuItems.Add(new System.Windows.Forms.MenuItem("Arm " + label, (s, e) =>
                    {
                        string msg; var tuner = _monitorService.GameTuner.GetTuner(id);
                        if (tuner != null) tuner.Apply(out msg);
                        _notifyIcon.ShowBalloonTip(1500, "Zenith Quick-Arm", label + " armed.", System.Windows.Forms.ToolTipIcon.Info);
                        UpdateLatencyReductionBadge();
                    }));
                }
                menu.MenuItems.Add(presetMenu);
                menu.MenuItems.Add(new System.Windows.Forms.MenuItem("-"));
                menu.MenuItems.Add(new System.Windows.Forms.MenuItem("Exit Zenith", (s, e) => { _isExplicitExit = true; Close(); }));

                _notifyIcon.ContextMenu = menu;
                _notifyIcon.DoubleClick += (s, e) => RestoreFromTray();
            }
            catch (Exception ex) { Debug.WriteLine("[Tray] Init: " + ex.Message); }
        }

        public void RestoreFromTray()
        {
            try
            {
                if (Visibility != Visibility.Visible) Show();
                if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                Activate(); Topmost = true; Topmost = false; Focus();
                IntPtr h = new System.Windows.Interop.WindowInteropHelper(this).Handle;
                if (h != IntPtr.Zero) { ShowWindow(h, SW_SHOW); ShowWindow(h, SW_RESTORE); SetForegroundWindow(h); }
            }
            catch (Exception ex) { Debug.WriteLine("[Tray] Restore: " + ex.Message); }
            _monitorService.TriggerTelemetryRefresh();
        }

        private void MainWindow_StateChanged(object sender, EventArgs e)
        {
            if (WindowState == WindowState.Minimized) { Hide(); _monitorService.MemoryService.TrimSelfMemory(); return; }
            bool max = WindowState == WindowState.Maximized;
            if (IconMaximize != null && IconRestore != null) { IconMaximize.Visibility = max ? Visibility.Collapsed : Visibility.Visible; IconRestore.Visibility = max ? Visibility.Visible : Visibility.Collapsed; }
            if (BtnWinMaximize != null) BtnWinMaximize.ToolTip = max ? "Restore Down" : "Maximize / Fullscreen";
            if (RootGrid != null) RootGrid.Margin = new Thickness(max ? 7 : 0);
            _monitorService.TriggerTelemetryRefresh();
        }

        private void MainWindow_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isExplicitExit && _monitorService != null && _monitorService.Settings != null && _monitorService.Settings.MinimizeToSystemTray)
            {
                e.Cancel = true; Hide();
                if (_notifyIcon != null) _notifyIcon.ShowBalloonTip(1500, "Zenith Game Optimizer", "Running quietly in the system tray.", System.Windows.Forms.ToolTipIcon.None);
                _monitorService.MemoryService.TrimSelfMemory();
                return;
            }
            try
            {
                if (_monitorService != null && _monitorService.Settings != null)
                {
                    _monitorService.Settings.ToolActiveStates = new Dictionary<string, bool>(_toolActiveStates);
                    _monitorService.Settings.Theme = _isDarkMode ? "Dark" : "Light";
                    _monitorService.Settings.Save();
                }
            }
            catch (Exception ex) { Debug.WriteLine("[Tray] Save: " + ex.Message); }

            if (_notifyIcon != null) { _notifyIcon.Visible = false; _notifyIcon.Dispose(); }
            if (_persistentIconBig != null) { try { _persistentIconBig.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } _persistentIconBig = null; }
            if (_persistentIconSmall != null) { try { _persistentIconSmall.Dispose(); } catch (Exception ex) { Debug.WriteLine(ex.Message); } _persistentIconSmall = null; }
            try
            {
                if (_fpsLockStateHandler != null) { UI.FpsMeterOverlay.Instance.OnLockStateChanged -= _fpsLockStateHandler; _fpsLockStateHandler = null; }
                UI.FpsMeterOverlay.Instance.Dispose();
                RobloxBidSniperService.Instance.Dispose();
            }
            catch (Exception ex) { Debug.WriteLine("[Tray] Cleanup: " + ex.Message); }
            _monitorService.Dispose();
        }
    }
}
