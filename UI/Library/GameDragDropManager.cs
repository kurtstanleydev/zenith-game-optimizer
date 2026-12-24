using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ZenithOptimizer.Models;

namespace ZenithOptimizer.UI.Library
{
    public class GameDragDropManager
    {
        private static readonly SolidColorBrush FallbackDropBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(59, 130, 246)));
        private static SolidColorBrush FreezeBrush(SolidColorBrush b) { if (b.CanFreeze) b.Freeze(); return b; }

        private Point _dragStartPos;
        private GameProfile _draggedProfile;
        private readonly Action<string, string> _onReorder;

        public GameDragDropManager(Action<string, string> onReorder) { _onReorder = onReorder; }

        public void Attach(Border item, GameProfile profile)
        {
            if (item == null || profile == null) return;
            item.AllowDrop = true;
            Brush defBorder = item.BorderBrush; Thickness defThick = item.BorderThickness;

            item.PreviewMouseLeftButtonDown += (s, e) => { if (!IsInteractiveOrToolsElement((DependencyObject)e.OriginalSource)) { _dragStartPos = e.GetPosition(null); _draggedProfile = profile; } };
            item.PreviewMouseLeftButtonUp += (s, e) => _draggedProfile = null;
            item.PreviewMouseMove += (s, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || _draggedProfile != profile) return;
                Point cur = e.GetPosition(null);
                if (Math.Abs(cur.X - _dragStartPos.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(cur.Y - _dragStartPos.Y) > SystemParameters.MinimumVerticalDragDistance)
                { _draggedProfile = null; DragDrop.DoDragDrop(item, new DataObject("ZenithGameDragId", profile.Id), DragDropEffects.Move); }
            };
            item.DragEnter += (s, e) =>
            {
                if (!e.Data.GetDataPresent("ZenithGameDragId")) return;
                string src = (string)e.Data.GetData("ZenithGameDragId");
                if (!string.IsNullOrEmpty(src) && src != profile.Id)
                { item.BorderBrush = item.TryFindResource("AccentBlue") as Brush ?? item.TryFindResource("AccentAction") as Brush ?? FallbackDropBrush; item.BorderThickness = new Thickness(1.5); }
            };
            item.DragLeave += (s, e) => { item.BorderBrush = defBorder; item.BorderThickness = defThick; };
            item.DragOver += (s, e) => { if (e.Data.GetDataPresent("ZenithGameDragId")) { e.Effects = DragDropEffects.Move; e.Handled = true; } };
            item.Drop += (s, e) =>
            {
                item.BorderBrush = defBorder; item.BorderThickness = defThick;
                if (!e.Data.GetDataPresent("ZenithGameDragId")) return;
                string src = (string)e.Data.GetData("ZenithGameDragId");
                if (!string.IsNullOrEmpty(src) && src != profile.Id && _onReorder != null) _onReorder(src, profile.Id);
            };
        }

        public static bool Reorder(OptimizationSettings settings, List<GameProfile> profiles, string sourceId, string targetId, out string movedGameName)
        {
            movedGameName = sourceId;
            if (settings == null || profiles == null) return false;
            var order = settings.CustomGameOrder ?? new List<string>();
            foreach (var p in profiles) if ((p.IsInstalled || p.IsCustom || p.IsActive) && !order.Contains(p.Id)) order.Add(p.Id);
            if (!string.IsNullOrEmpty(sourceId) && !order.Contains(sourceId)) order.Add(sourceId);
            if (!string.IsNullOrEmpty(targetId) && !order.Contains(targetId)) order.Add(targetId);

            int s = order.IndexOf(sourceId), t = order.IndexOf(targetId);
            if (s < 0 || t < 0 || s == t) return false;
            order.RemoveAt(s); order.Insert(t, sourceId);
            settings.CustomGameOrder = order; settings.GameSortMode = "Custom"; settings.Save();
            var moved = profiles.Find(p => p.Id == sourceId);
            if (moved != null) movedGameName = moved.Name;
            return true;
        }

        public static bool IsInteractiveOrToolsElement(DependencyObject el)
        {
            while (el != null)
            {
                if (el is ButtonBase || el is TextBox || el is ComboBox || el is ComboBoxItem || el is Slider || el is ScrollBar) return true;
                var fe = el as FrameworkElement;
                if (fe != null && (fe.Tag as string == "ToolsPanel" || fe.Name == "ToolsPanel")) return true;
                el = (el is Visual || el is System.Windows.Media.Media3D.Visual3D) ? VisualTreeHelper.GetParent(el) : LogicalTreeHelper.GetParent(el);
            }
            return false;
        }
    }
}
