using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using AuraAudio.Core.Models;
using AuraAudio.UI.Helpers;
using AuraAudio.UI.ViewModels;

namespace AuraAudio.UI.Views;

/// <summary>
/// v2.0.0 Albums Grid Screen (03_design_spec.md Part B.3):
/// Virtualized single-pass GridG (6 / 5 / 4 / 3 frameless SquareLockup columns),
/// dual-corner hover buttons, Sort selector, inline quick filter, and drag-album-to-playlist support.
/// </summary>
public partial class AlbumsView : UserControl
{
    private Point _dragStartPoint;
    private bool _didDrag;

    public AlbumsView()
    {
        InitializeComponent();
    }

    private void ClearAlbumFilter_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.AlbumFilterQuery = string.Empty;
        }
    }

    private void AlbumTile_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(null);
        _didDrag = false;
    }

    private void AlbumTile_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _didDrag) return;
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;

        Point current = e.GetPosition(null);
        if (Math.Abs(current.X - _dragStartPoint.X) > SystemParameters.MinimumHorizontalDragDistance ||
            Math.Abs(current.Y - _dragStartPoint.Y) > SystemParameters.MinimumVerticalDragDistance)
        {
            if (sender is FrameworkElement fe && fe.DataContext is Album album)
            {
                _didDrag = true;
                DragDrop.DoDragDrop(fe, new DataObject(typeof(Album), album), DragDropEffects.Copy);
            }
        }
    }

    private void AlbumTile_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_didDrag || IsInsideButton(e.OriginalSource as DependencyObject)) return;
        if (sender is FrameworkElement fe && fe.DataContext is Album album && DataContext is MainViewModel vm)
        {
            vm.OpenAlbumDetailCommand.Execute(album);
        }
    }

    private void MoreButton_Click(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not DependencyObject origin) return;
        DependencyObject? cur = origin;
        while (cur != null)
        {
            if (cur is FrameworkElement fe && fe.ContextMenu != null)
            {
                fe.ContextMenu.PlacementTarget = fe;
                fe.ContextMenu.Placement = PlacementMode.MousePoint;
                fe.ContextMenu.IsOpen = true;
                return;
            }
            cur = AuraAudio.UI.Helpers.TreeNavigationHelper.GetParent(cur);
        }
    }

    private void AlbumTile_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not FrameworkElement tile) return;

        if ((e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))) &&
            FluidBehaviors.OpenRowContextMenu(tile))
        {
            e.Handled = true;
            return;
        }

        if ((e.Key == Key.Enter || (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None)) &&
            !FluidBehaviors.IsInsideButton(e.OriginalSource as DependencyObject) &&
            tile.DataContext is Album album &&
            DataContext is MainViewModel vm)
        {
            vm.OpenAlbumDetailCommand.Execute(album);
            e.Handled = true;
        }
    }

    private void AlbumTile_OverlayShow(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement tile) return;
        var overlay = FindHoverOverlay(tile);
        if (overlay == null) return;

        overlay.Visibility = Visibility.Visible;
        SpringAnimator.SpringOpacity(overlay, 1.0, response: 0.14);
    }

    private void AlbumTile_OverlayHide(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement tile) return;
        if (tile.IsMouseOver || tile.IsKeyboardFocusWithin) return;

        var overlay = FindHoverOverlay(tile);
        if (overlay == null) return;

        SpringAnimator.SpringOpacity(
            overlay,
            0.0,
            response: 0.12,
            onComplete: () =>
            {
                if (!tile.IsMouseOver && !tile.IsKeyboardFocusWithin)
                {
                    overlay.Visibility = Visibility.Collapsed;
                }
            });
    }

    private static Border? FindHoverOverlay(DependencyObject root)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is Border b && b.Name == "HoverOverlay")
            {
                return b;
            }
            var nested = FindHoverOverlay(child);
            if (nested != null) return nested;
        }
        return null;
    }

    private static bool IsInsideButton(DependencyObject? source) =>
        FluidBehaviors.IsInsideButton(source);
}
