using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AuraAudio.UI.Helpers;

/// <summary>
/// Attached behaviors implementing fluid Apple-style physical interaction rules for WPF:
/// immediate pointer-down press feedback, hover lift springs, and 1:1 direct slider scrubbing.
/// </summary>
public static class FluidBehaviors
{
    public static readonly DependencyProperty EnablePressScaleProperty =
        DependencyProperty.RegisterAttached(
            "EnablePressScale",
            typeof(bool),
            typeof(FluidBehaviors),
            new PropertyMetadata(false, OnEnablePressScaleChanged));

    public static bool GetEnablePressScale(DependencyObject obj) => (bool)obj.GetValue(EnablePressScaleProperty);
    public static void SetEnablePressScale(DependencyObject obj, bool value) => obj.SetValue(EnablePressScaleProperty, value);

    public static readonly DependencyProperty PressScaleProperty =
        DependencyProperty.RegisterAttached(
            "PressScale",
            typeof(double),
            typeof(FluidBehaviors),
            new PropertyMetadata(0.97));

    public static double GetPressScale(DependencyObject obj) => (double)obj.GetValue(PressScaleProperty);
    public static void SetPressScale(DependencyObject obj, double value) => obj.SetValue(PressScaleProperty, value);

    public static readonly DependencyProperty EnableHoverLiftProperty =
        DependencyProperty.RegisterAttached(
            "EnableHoverLift",
            typeof(bool),
            typeof(FluidBehaviors),
            new PropertyMetadata(false, OnEnableHoverLiftChanged));

    public static bool GetEnableHoverLift(DependencyObject obj) => (bool)obj.GetValue(EnableHoverLiftProperty);
    public static void SetEnableHoverLift(DependencyObject obj, bool value) => obj.SetValue(EnableHoverLiftProperty, value);

    public static readonly DependencyProperty HoverScaleProperty =
        DependencyProperty.RegisterAttached(
            "HoverScale",
            typeof(double),
            typeof(FluidBehaviors),
            new PropertyMetadata(1.02));

    public static double GetHoverScale(DependencyObject obj) => (double)obj.GetValue(HoverScaleProperty);
    public static void SetHoverScale(DependencyObject obj, double value) => obj.SetValue(HoverScaleProperty, value);

    public static readonly DependencyProperty EnableDirectScrubProperty =
        DependencyProperty.RegisterAttached(
            "EnableDirectScrub",
            typeof(bool),
            typeof(FluidBehaviors),
            new PropertyMetadata(false, OnEnableDirectScrubChanged));

    public static bool GetEnableDirectScrub(DependencyObject obj) => (bool)obj.GetValue(EnableDirectScrubProperty);
    public static void SetEnableDirectScrub(DependencyObject obj, bool value) => obj.SetValue(EnableDirectScrubProperty, value);

    private static readonly DependencyProperty IsTrackScrubbingProperty =
        DependencyProperty.RegisterAttached(
            "IsTrackScrubbing",
            typeof(bool),
            typeof(FluidBehaviors),
            new PropertyMetadata(false));

    private static readonly DependencyProperty IsThumbDraggingProperty =
        DependencyProperty.RegisterAttached(
            "IsThumbDragging",
            typeof(bool),
            typeof(FluidBehaviors),
            new PropertyMetadata(false));

    public static readonly DependencyProperty SpinWhileVisibleProperty =
        DependencyProperty.RegisterAttached(
            "SpinWhileVisible",
            typeof(bool),
            typeof(FluidBehaviors),
            new PropertyMetadata(false, OnSpinWhileVisibleChanged));

    public static bool GetSpinWhileVisible(DependencyObject obj) => (bool)obj.GetValue(SpinWhileVisibleProperty);
    public static void SetSpinWhileVisible(DependencyObject obj, bool value) => obj.SetValue(SpinWhileVisibleProperty, value);

    private static readonly DependencyProperty IsSpinActiveProperty =
        DependencyProperty.RegisterAttached(
            "IsSpinActive",
            typeof(bool),
            typeof(FluidBehaviors),
            new PropertyMetadata(false));

    private static readonly DependencyProperty SpinnerReducedMotionCallbackProperty =
        DependencyProperty.RegisterAttached(
            "SpinnerReducedMotionCallback",
            typeof(Action),
            typeof(FluidBehaviors),
            new PropertyMetadata(null));

    internal static bool IsSpinningForTest(DependencyObject obj) => (bool)obj.GetValue(IsSpinActiveProperty);

    public static readonly DependencyProperty RespectReducedMotionPopupProperty =
        DependencyProperty.RegisterAttached(
            "RespectReducedMotionPopup",
            typeof(bool),
            typeof(FluidBehaviors),
            new PropertyMetadata(false, OnRespectReducedMotionPopupChanged));

    public static bool GetRespectReducedMotionPopup(DependencyObject obj) => (bool)obj.GetValue(RespectReducedMotionPopupProperty);
    public static void SetRespectReducedMotionPopup(DependencyObject obj, bool value) => obj.SetValue(RespectReducedMotionPopupProperty, value);

    private static readonly DependencyProperty PopupReducedMotionCallbackProperty =
        DependencyProperty.RegisterAttached(
            "PopupReducedMotionCallback",
            typeof(Action),
            typeof(FluidBehaviors),
            new PropertyMetadata(null));

    private static void OnEnablePressScaleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement el) return;

        el.PreviewMouseLeftButtonDown -= Press_OnMouseDown;
        el.PreviewMouseLeftButtonUp -= Press_OnMouseUp;
        el.MouseLeave -= Press_OnMouseLeave;
        el.LostMouseCapture -= Press_OnLostCapture;

        if ((bool)e.NewValue)
        {
            SpringAnimator.EnsureTransformGroup(el);
            el.PreviewMouseLeftButtonDown += Press_OnMouseDown;
            el.PreviewMouseLeftButtonUp += Press_OnMouseUp;
            el.MouseLeave += Press_OnMouseLeave;
            el.LostMouseCapture += Press_OnLostCapture;
        }
    }

    private static void Press_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement el && el.IsEnabled && !SpringAnimator.IsReducedMotion)
        {
            SpringAnimator.SpringScale(el, GetPressScale(el), dampingRatio: 1.0, response: 0.12);
        }
    }

    private static void Press_OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement el)
        {
            SpringAnimator.SpringScale(el, 1.0, dampingRatio: 1.0, response: 0.22);
        }
    }

    private static void Press_OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el)
        {
            SpringAnimator.SpringScale(el, 1.0, dampingRatio: 1.0, response: 0.22);
        }
    }

    private static void Press_OnLostCapture(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el)
        {
            SpringAnimator.SpringScale(el, 1.0, dampingRatio: 1.0, response: 0.22);
        }
    }

    private static void OnEnableHoverLiftChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not UIElement el) return;

        el.MouseEnter -= Lift_OnMouseEnter;
        el.MouseLeave -= Lift_OnMouseLeave;
        el.PreviewMouseLeftButtonDown -= Lift_OnMouseDown;
        el.PreviewMouseLeftButtonUp -= Lift_OnMouseUp;

        if ((bool)e.NewValue)
        {
            SpringAnimator.EnsureTransformGroup(el);
            el.MouseEnter += Lift_OnMouseEnter;
            el.MouseLeave += Lift_OnMouseLeave;
            el.PreviewMouseLeftButtonDown += Lift_OnMouseDown;
            el.PreviewMouseLeftButtonUp += Lift_OnMouseUp;
        }
    }

    private static void Lift_OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el && el.IsEnabled && !SpringAnimator.IsReducedMotion)
        {
            SpringAnimator.SpringScale(el, GetHoverScale(el), dampingRatio: 1.0, response: 0.22);
            SpringAnimator.SpringTranslateY(el, -2.0, dampingRatio: 1.0, response: 0.22);
        }
    }

    private static void Lift_OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is UIElement el)
        {
            SpringAnimator.SpringScale(el, 1.0, dampingRatio: 1.0, response: 0.24);
            SpringAnimator.SpringTranslateY(el, 0.0, dampingRatio: 1.0, response: 0.24);
        }
    }

    private static void Lift_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement el && el.IsEnabled && !SpringAnimator.IsReducedMotion)
        {
            SpringAnimator.SpringScale(el, 0.97, dampingRatio: 1.0, response: 0.12);
            SpringAnimator.SpringTranslateY(el, 0.0, dampingRatio: 1.0, response: 0.12);
        }
    }

    private static void Lift_OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is UIElement el && el.IsEnabled)
        {
            bool lift = el.IsMouseOver && !SpringAnimator.IsReducedMotion;
            double target = lift ? GetHoverScale(el) : 1.0;
            double targetY = lift ? -2.0 : 0.0;
            SpringAnimator.SpringScale(el, target, dampingRatio: 1.0, response: 0.22);
            SpringAnimator.SpringTranslateY(el, targetY, dampingRatio: 1.0, response: 0.22);
        }
    }

    private static void OnEnableDirectScrubChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Slider slider) return;

        slider.PreviewMouseLeftButtonDown -= Scrub_OnMouseDown;
        slider.PreviewMouseMove -= Scrub_OnMouseMove;
        slider.PreviewMouseLeftButtonUp -= Scrub_OnMouseUp;
        slider.LostMouseCapture -= Scrub_OnLostCapture;
        slider.MouseEnter -= Scrub_OnVisualStateChanged;
        slider.MouseLeave -= Scrub_OnVisualStateChanged;
        slider.GotKeyboardFocus -= Scrub_OnVisualStateChanged;
        slider.LostKeyboardFocus -= Scrub_OnVisualStateChanged;
        slider.RemoveHandler(Thumb.DragStartedEvent, new DragStartedEventHandler(Scrub_OnThumbDragStarted));
        slider.RemoveHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler(Scrub_OnThumbDragCompleted));

        if ((bool)e.NewValue)
        {
            slider.IsMoveToPointEnabled = false;
            slider.PreviewMouseLeftButtonDown += Scrub_OnMouseDown;
            slider.PreviewMouseMove += Scrub_OnMouseMove;
            slider.PreviewMouseLeftButtonUp += Scrub_OnMouseUp;
            slider.LostMouseCapture += Scrub_OnLostCapture;
            slider.MouseEnter += Scrub_OnVisualStateChanged;
            slider.MouseLeave += Scrub_OnVisualStateChanged;
            slider.GotKeyboardFocus += Scrub_OnVisualStateChanged;
            slider.LostKeyboardFocus += Scrub_OnVisualStateChanged;
            slider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler(Scrub_OnThumbDragStarted), handledEventsToo: true);
            slider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler(Scrub_OnThumbDragCompleted), handledEventsToo: true);
        }
    }

    private static void Scrub_OnVisualStateChanged(object sender, RoutedEventArgs e)
    {
        if (sender is Slider slider)
        {
            UpdateElasticScrubberVisuals(slider);
        }
    }

    private static void Scrub_OnThumbDragStarted(object sender, DragStartedEventArgs e)
    {
        if (sender is Slider slider)
        {
            slider.SetValue(IsThumbDraggingProperty, true);
            UpdateElasticScrubberVisuals(slider);
        }
    }

    private static void Scrub_OnThumbDragCompleted(object sender, DragCompletedEventArgs e)
    {
        if (sender is Slider slider)
        {
            slider.SetValue(IsThumbDraggingProperty, false);
            UpdateElasticScrubberVisuals(slider);
        }
    }

    private static void Scrub_OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Slider slider || !slider.IsEnabled) return;
        if (IsInsideThumb(e.OriginalSource as DependencyObject))
        {
            UpdateElasticScrubberVisuals(slider);
            return;
        }

        slider.SetValue(IsTrackScrubbingProperty, true);
        UpdateSliderValueFromPointer(slider, e);
        slider.CaptureMouse();
        UpdateElasticScrubberVisuals(slider);
    }

    private static void Scrub_OnMouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not Slider slider) return;
        if (!(bool)slider.GetValue(IsTrackScrubbingProperty)) return;

        if (e.LeftButton == MouseButtonState.Pressed)
        {
            UpdateSliderValueFromPointer(slider, e);
        }
        else
        {
            EndTrackScrub(slider);
        }
    }

    private static void Scrub_OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is Slider slider && (bool)slider.GetValue(IsTrackScrubbingProperty))
        {
            UpdateSliderValueFromPointer(slider, e);
            EndTrackScrub(slider);
        }
    }

    private static void Scrub_OnLostCapture(object sender, MouseEventArgs e)
    {
        if (sender is Slider slider)
        {
            slider.SetValue(IsTrackScrubbingProperty, false);
            UpdateElasticScrubberVisuals(slider);
        }
    }

    private static void EndTrackScrub(Slider slider)
    {
        slider.SetValue(IsTrackScrubbingProperty, false);
        if (slider.IsMouseCaptured)
        {
            slider.ReleaseMouseCapture();
        }
        UpdateElasticScrubberVisuals(slider);
    }

    /// <summary>
    /// Spring-driven elastic scrubber expansion (3px <-> 6px track, smooth thumb opacity &amp; active drag scale)
    /// that stays expanded throughout pointer-captured dragging even if the cursor leaves the slider bounds.
    /// </summary>
    public static void UpdateElasticScrubberVisuals(Slider slider)
    {
        if (slider.Template == null) return;

        bool isTrackScrubbing = (bool)slider.GetValue(IsTrackScrubbingProperty);
        bool isThumbDragging = (bool)slider.GetValue(IsThumbDraggingProperty);
        bool isDragging = isTrackScrubbing || isThumbDragging;
        bool isExpanded = slider.IsMouseOver || slider.IsKeyboardFocused || isDragging;

        if (slider.Template.FindName("ElasticTrackBackground", slider) is Border trackBg)
        {
            double targetHeight = isExpanded ? 6.0 : 3.0;
            SpringAnimator.SpringHeight(trackBg, targetHeight, dampingRatio: 1.0, response: 0.16);
        }

        if (slider.Template.FindName("DecreaseBarButton", slider) is RepeatButton decreaseBtn &&
            decreaseBtn.Template?.FindName("ElasticFillBar", decreaseBtn) is Border fillBar)
        {
            double targetHeight = isExpanded ? 6.0 : 3.0;
            SpringAnimator.SpringHeight(fillBar, targetHeight, dampingRatio: 1.0, response: 0.16);
        }

        if (slider.Template.FindName("ThumbControl", slider) is Thumb thumb)
        {
            bool isElasticStyle = slider.Template.FindName("ElasticTrackBackground", slider) != null;
            if (isElasticStyle)
            {
                SpringAnimator.SpringOpacity(thumb, isExpanded ? 1.0 : 0.0, response: 0.14);
            }
            else
            {
                SpringAnimator.SpringOpacity(thumb, isExpanded ? 1.0 : 0.88, response: 0.14);
            }

            double targetThumbScale = (!SpringAnimator.IsReducedMotion && isDragging) ? 1.15 : 1.0;
            SpringAnimator.SpringScale(thumb, targetThumbScale, dampingRatio: 1.0, response: 0.14);
        }
    }

    private static void UpdateSliderValueFromPointer(Slider slider, MouseEventArgs e)
    {
        if (slider.Template?.FindName("PART_Track", slider) is Track track &&
            (track.Orientation == Orientation.Vertical ? track.ActualHeight : track.ActualWidth) > 0)
        {
            slider.Value = ComputeValueFromTrackPoint(slider, track, e.GetPosition(track));
        }
        else if (slider.ActualWidth > 0)
        {
            double ratio = Math.Clamp(e.GetPosition(slider).X / slider.ActualWidth, 0.0, 1.0);
            if (slider.IsDirectionReversed) ratio = 1.0 - ratio;
            slider.Value = Math.Clamp(
                slider.Minimum + ratio * (slider.Maximum - slider.Minimum),
                slider.Minimum,
                slider.Maximum);
        }
    }

    internal static double ComputeValueFromTrackPoint(Slider slider, Track track, Point pt)
    {
        double min = slider.Minimum;
        double max = slider.Maximum;
        if (max <= min) return min;

        double ratio;
        if (track.Orientation == Orientation.Vertical)
        {
            double trackHeight = track.ActualHeight;
            if (trackHeight <= 0) return slider.Value;
            double thumbHeight = track.Thumb?.ActualHeight ?? 0.0;
            double travel = trackHeight - thumbHeight;
            ratio = travel > 0.0
                ? Math.Clamp((pt.Y - (thumbHeight * 0.5)) / travel, 0.0, 1.0)
                : Math.Clamp(pt.Y / trackHeight, 0.0, 1.0);
            ratio = track.IsDirectionReversed ? ratio : (1.0 - ratio);
        }
        else
        {
            double trackWidth = track.ActualWidth;
            if (trackWidth <= 0) return slider.Value;
            double thumbWidth = track.Thumb?.ActualWidth ?? 0.0;
            double travel = trackWidth - thumbWidth;
            ratio = travel > 0.0
                ? Math.Clamp((pt.X - (thumbWidth * 0.5)) / travel, 0.0, 1.0)
                : Math.Clamp(pt.X / trackWidth, 0.0, 1.0);
            if (track.IsDirectionReversed) ratio = 1.0 - ratio;
        }

        return Math.Clamp(min + ratio * (max - min), min, max);
    }

    private static bool IsInsideThumb(DependencyObject? source) =>
        TreeNavigationHelper.FindAncestor<Thumb>(source) != null;

    /// <summary>
    /// Opens the ancestor ListBoxItem ContextMenu when triggered by mouse click or keyboard activation.
    /// </summary>
    public static void OpenAncestorContextMenu(DependencyObject? origin)
    {
        var item = TreeNavigationHelper.FindAncestor<ListBoxItem>(origin);
        if (item != null && item.ContextMenu != null)
        {
            item.IsSelected = true;
            item.Focus();
            bool fromKeyboard = origin is UIElement u && u.IsKeyboardFocused;
            OpenContextMenu(item.ContextMenu, item, fromKeyboard ? PlacementMode.Bottom : PlacementMode.MousePoint);
        }
    }

    /// <summary>
    /// Opens a ContextMenu anchored to a target element with consistent placement behavior.
    /// </summary>
    public static void OpenContextMenu(ContextMenu menu, UIElement placementTarget, PlacementMode placement = PlacementMode.Bottom)
    {
        menu.PlacementTarget = placementTarget;
        menu.Placement = placement;
        menu.IsOpen = true;
    }

    private static void OnSpinWhileVisibleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement fe) return;

        fe.Loaded -= Spinner_OnStateEvent;
        fe.Unloaded -= Spinner_OnUnloaded;
        fe.IsVisibleChanged -= Spinner_OnIsVisibleChanged;
        DetachReducedMotionHandler(fe, SpinnerReducedMotionCallbackProperty);

        if ((bool)e.NewValue)
        {
            EnsureRotateTransform(fe);
            fe.Loaded += Spinner_OnStateEvent;
            fe.Unloaded += Spinner_OnUnloaded;
            fe.IsVisibleChanged += Spinner_OnIsVisibleChanged;
            if (fe.IsLoaded)
            {
                AttachSpinnerReducedMotionHandler(fe);
            }
            UpdateSpinnerAnimation(fe);
        }
        else
        {
            StopSpinnerAnimation(fe);
        }
    }

    private static void Spinner_OnStateEvent(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe)
        {
            AttachSpinnerReducedMotionHandler(fe);
            UpdateSpinnerAnimation(fe);
        }
    }

    private static void Spinner_OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe)
        {
            DetachReducedMotionHandler(fe, SpinnerReducedMotionCallbackProperty);
            StopSpinnerAnimation(fe);
        }
    }

    private static void Spinner_OnIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is FrameworkElement fe)
        {
            UpdateSpinnerAnimation(fe);
        }
    }

    private static void AttachSpinnerReducedMotionHandler(FrameworkElement fe)
    {
        if (fe.GetValue(SpinnerReducedMotionCallbackProperty) is Action) return;

        void Handler()
        {
            if (fe.Dispatcher.CheckAccess())
            {
                UpdateSpinnerAnimation(fe);
            }
            else
            {
                fe.Dispatcher.BeginInvoke(() => UpdateSpinnerAnimation(fe));
            }
        }

        fe.SetValue(SpinnerReducedMotionCallbackProperty, (Action)Handler);
        SpringAnimator.ReducedMotionChanged += Handler;
    }

    private static void UpdateSpinnerAnimation(FrameworkElement fe)
    {
        bool shouldSpin = GetSpinWhileVisible(fe) && fe.IsLoaded && fe.IsVisible && !SpringAnimator.IsReducedMotion;
        if (!shouldSpin)
        {
            StopSpinnerAnimation(fe);
            return;
        }

        if ((bool)fe.GetValue(IsSpinActiveProperty))
        {
            return;
        }

        var rotate = EnsureRotateTransform(fe);
        var anim = new DoubleAnimation(0.0, 360.0, new Duration(TimeSpan.FromSeconds(0.9)))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        rotate.BeginAnimation(RotateTransform.AngleProperty, anim, HandoffBehavior.SnapshotAndReplace);
        fe.SetValue(IsSpinActiveProperty, true);
    }

    private static void StopSpinnerAnimation(FrameworkElement fe)
    {
        if (fe.RenderTransform is RotateTransform rotate)
        {
            rotate.BeginAnimation(RotateTransform.AngleProperty, null);
            rotate.Angle = 0.0;
        }
        fe.SetValue(IsSpinActiveProperty, false);
    }

    private static RotateTransform EnsureRotateTransform(FrameworkElement fe)
    {
        fe.RenderTransformOrigin = new Point(0.5, 0.5);
        if (fe.RenderTransform is RotateTransform existing && !existing.IsFrozen)
        {
            return existing;
        }

        var rotate = new RotateTransform(0.0);
        fe.RenderTransform = rotate;
        return rotate;
    }

    private static void OnRespectReducedMotionPopupChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not Popup popup) return;

        popup.Loaded -= Popup_OnLoaded;
        popup.Unloaded -= Popup_OnUnloaded;
        popup.Opened -= Popup_OnOpened;
        DetachReducedMotionHandler(popup, PopupReducedMotionCallbackProperty);

        if ((bool)e.NewValue)
        {
            popup.Loaded += Popup_OnLoaded;
            popup.Unloaded += Popup_OnUnloaded;
            popup.Opened += Popup_OnOpened;
            if (popup.IsLoaded)
            {
                AttachPopupReducedMotionHandler(popup);
            }
            UpdatePopupAnimation(popup);
        }
    }

    private static void Popup_OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Popup popup)
        {
            AttachPopupReducedMotionHandler(popup);
            UpdatePopupAnimation(popup);
        }
    }

    private static void Popup_OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is Popup popup)
        {
            DetachReducedMotionHandler(popup, PopupReducedMotionCallbackProperty);
        }
    }

    private static void Popup_OnOpened(object? sender, EventArgs e)
    {
        if (sender is Popup popup)
        {
            UpdatePopupAnimation(popup);
        }
    }

    private static void AttachPopupReducedMotionHandler(Popup popup)
    {
        if (popup.GetValue(PopupReducedMotionCallbackProperty) is Action) return;

        void Handler()
        {
            if (popup.Dispatcher.CheckAccess())
            {
                UpdatePopupAnimation(popup);
            }
            else
            {
                popup.Dispatcher.BeginInvoke(() => UpdatePopupAnimation(popup));
            }
        }

        popup.SetValue(PopupReducedMotionCallbackProperty, (Action)Handler);
        SpringAnimator.ReducedMotionChanged += Handler;
    }

    private static void UpdatePopupAnimation(Popup popup)
    {
        PopupAnimation desired = SpringAnimator.IsReducedMotion ? PopupAnimation.None : PopupAnimation.Fade;
        if (popup.PopupAnimation != desired)
        {
            popup.PopupAnimation = desired;
        }
    }

    private static void DetachReducedMotionHandler(DependencyObject target, DependencyProperty handlerProp)
    {
        if (target.GetValue(handlerProp) is Action handler)
        {
            SpringAnimator.ReducedMotionChanged -= handler;
            target.ClearValue(handlerProp);
        }
    }

    public static readonly DependencyProperty DisplayRowIndexProperty =
        DependencyProperty.RegisterAttached(
            "DisplayRowIndex",
            typeof(string),
            typeof(FluidBehaviors),
            new PropertyMetadata(string.Empty));

    public static string GetDisplayRowIndex(DependencyObject obj) => (string)obj.GetValue(DisplayRowIndexProperty);
    public static void SetDisplayRowIndex(DependencyObject obj, string value) => obj.SetValue(DisplayRowIndexProperty, value);

    public static readonly DependencyProperty EnableAutoRowIndexProperty =
        DependencyProperty.RegisterAttached(
            "EnableAutoRowIndex",
            typeof(bool),
            typeof(FluidBehaviors),
            new PropertyMetadata(false, OnEnableAutoRowIndexChanged));

    public static bool GetEnableAutoRowIndex(DependencyObject obj) => (bool)obj.GetValue(EnableAutoRowIndexProperty);
    public static void SetEnableAutoRowIndex(DependencyObject obj, bool value) => obj.SetValue(EnableAutoRowIndexProperty, value);

    private static readonly DependencyProperty RowIndexRefreshActionProperty =
        DependencyProperty.RegisterAttached(
            "RowIndexRefreshAction",
            typeof(Action),
            typeof(FluidBehaviors),
            new PropertyMetadata(null));

    private static readonly DependencyProperty RowIndexItemsChangedHandlerProperty =
        DependencyProperty.RegisterAttached(
            "RowIndexItemsChangedHandler",
            typeof(ItemsChangedEventHandler),
            typeof(FluidBehaviors),
            new PropertyMetadata(null));

    private static readonly DependencyProperty RowIndexStatusChangedHandlerProperty =
        DependencyProperty.RegisterAttached(
            "RowIndexStatusChangedHandler",
            typeof(EventHandler),
            typeof(FluidBehaviors),
            new PropertyMetadata(null));

    private static void OnEnableAutoRowIndexChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ItemsControl itemsControl) return;

        itemsControl.Loaded -= AutoRowIndex_OnLoaded;
        itemsControl.Unloaded -= AutoRowIndex_OnUnloaded;
        DetachGeneratorHandlers(itemsControl);
        if (itemsControl is DataGrid dg)
        {
            dg.LoadingRow -= AutoRowIndex_OnLoadingRow;
            dg.Sorting -= AutoRowIndex_OnSorting;
        }
        DetachRowIndexRefresh(itemsControl);

        if ((bool)e.NewValue)
        {
            itemsControl.Loaded += AutoRowIndex_OnLoaded;
            itemsControl.Unloaded += AutoRowIndex_OnUnloaded;
            AttachGeneratorHandlers(itemsControl);
            if (itemsControl is DataGrid grid)
            {
                grid.LoadingRow += AutoRowIndex_OnLoadingRow;
                grid.Sorting += AutoRowIndex_OnSorting;
            }
            AttachRowIndexLanguageHandler(itemsControl);
            RefreshContainerRowIndices(itemsControl);
        }
    }

    private static void AutoRowIndex_OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is ItemsControl ic)
        {
            AttachGeneratorHandlers(ic);
            AttachRowIndexLanguageHandler(ic);
            RefreshContainerRowIndices(ic);
        }
    }

    private static void AutoRowIndex_OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is ItemsControl ic)
        {
            DetachGeneratorHandlers(ic);
            DetachRowIndexRefresh(ic);
        }
    }

    private static void AutoRowIndex_OnLoadingRow(object? sender, DataGridRowEventArgs e)
    {
        if (sender is ItemsControl ic)
        {
            int idx = ic.ItemContainerGenerator.IndexFromContainer(e.Row);
            if (idx < 0) idx = e.Row.GetIndex();
            SetDisplayRowIndex(e.Row, (idx + 1).ToString(LocalizationManager.ActiveCulture));
        }
    }

    private static void AutoRowIndex_OnSorting(object sender, DataGridSortingEventArgs e)
    {
        if (sender is ItemsControl ic)
        {
            ic.Dispatcher.BeginInvoke(() => RefreshContainerRowIndices(ic), System.Windows.Threading.DispatcherPriority.Loaded);
        }
    }

    private static void AttachGeneratorHandlers(ItemsControl ic)
    {
        if (ic.GetValue(RowIndexItemsChangedHandlerProperty) is null)
        {
            ItemsChangedEventHandler itemsChanged = (_, _) =>
                ic.Dispatcher.BeginInvoke(() => RefreshContainerRowIndices(ic), System.Windows.Threading.DispatcherPriority.Loaded);
            ic.SetValue(RowIndexItemsChangedHandlerProperty, itemsChanged);
            ic.ItemContainerGenerator.ItemsChanged += itemsChanged;
        }

        if (ic.GetValue(RowIndexStatusChangedHandlerProperty) is null)
        {
            EventHandler statusChanged = (_, _) =>
            {
                if (ic.ItemContainerGenerator.Status == GeneratorStatus.ContainersGenerated)
                {
                    ic.Dispatcher.BeginInvoke(() => RefreshContainerRowIndices(ic), System.Windows.Threading.DispatcherPriority.Loaded);
                }
            };
            ic.SetValue(RowIndexStatusChangedHandlerProperty, statusChanged);
            ic.ItemContainerGenerator.StatusChanged += statusChanged;
        }
    }

    private static void DetachGeneratorHandlers(ItemsControl ic)
    {
        if (ic.GetValue(RowIndexItemsChangedHandlerProperty) is ItemsChangedEventHandler itemsChanged)
        {
            ic.ItemContainerGenerator.ItemsChanged -= itemsChanged;
            ic.ClearValue(RowIndexItemsChangedHandlerProperty);
        }

        if (ic.GetValue(RowIndexStatusChangedHandlerProperty) is EventHandler statusChanged)
        {
            ic.ItemContainerGenerator.StatusChanged -= statusChanged;
            ic.ClearValue(RowIndexStatusChangedHandlerProperty);
        }
    }

    private static void AttachRowIndexLanguageHandler(ItemsControl ic)
    {
        if (ic.GetValue(RowIndexRefreshActionProperty) is Action) return;

        void OnLang()
        {
            if (ic.Dispatcher.CheckAccess())
            {
                RefreshContainerRowIndices(ic);
            }
            else
            {
                ic.Dispatcher.BeginInvoke(() => RefreshContainerRowIndices(ic));
            }
        }

        ic.SetValue(RowIndexRefreshActionProperty, (Action)OnLang);
        LocalizationManager.LanguageChanged += OnLang;
    }

    private static void DetachRowIndexRefresh(ItemsControl ic)
    {
        if (ic.GetValue(RowIndexRefreshActionProperty) is Action action)
        {
            LocalizationManager.LanguageChanged -= action;
            ic.ClearValue(RowIndexRefreshActionProperty);
        }
    }

    private static void RefreshByGenerator(ItemContainerGenerator generator)
    {
        for (int i = 0; i < generator.Items.Count; i++)
        {
            if (generator.ContainerFromIndex(i) is DependencyObject container)
            {
                SetDisplayRowIndex(container, (i + 1).ToString(LocalizationManager.ActiveCulture));
            }
        }
    }

    /// <summary>
    /// Updates <see cref="DisplayRowIndexProperty"/> (1-based) on every realized row container of an ItemsControl
    /// so displayed "#" numbering reflects current sort and filter order.
    /// </summary>
    public static void RefreshContainerRowIndices(ItemsControl? itemsControl)
    {
        if (itemsControl == null) return;
        RefreshByGenerator(itemsControl.ItemContainerGenerator);
    }

    /// <summary>
    /// Returns true if the given event source lies inside a ButtonBase (e.g. inline Play or More button).
    /// </summary>
    public static bool IsInsideButton(DependencyObject? source)
    {
        DependencyObject? current = source;
        while (current != null)
        {
            if (current is ButtonBase) return true;
            current = GetParentObject(current);
        }
        return false;
    }

    private static DependencyObject? GetParentObject(DependencyObject child)
    {
        if (child is Visual || child is System.Windows.Media.Media3D.Visual3D)
        {
            return VisualTreeHelper.GetParent(child) ?? LogicalTreeHelper.GetParent(child);
        }
        return LogicalTreeHelper.GetParent(child);
    }

    /// <summary>
    /// Opens a row's associated ContextMenu from keyboard shortcuts (Apps / Shift+F10) anchored cleanly to the row.
    /// </summary>
    public static bool OpenRowContextMenu(FrameworkElement? rowContainer, FrameworkElement? contextSource = null)
    {
        var menu = rowContainer?.ContextMenu ?? contextSource?.ContextMenu;
        if (menu == null && rowContainer != null)
        {
            menu = FindDescendantContextMenu(rowContainer);
        }
        if (menu == null || rowContainer == null) return false;

        menu.PlacementTarget = rowContainer;
        menu.Placement = PlacementMode.Bottom;
        menu.DataContext = rowContainer.DataContext;
        menu.IsOpen = true;
        return true;
    }

    private static ContextMenu? FindDescendantContextMenu(DependencyObject root)
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is FrameworkElement fe && fe.ContextMenu != null)
            {
                return fe.ContextMenu;
            }
            var nested = FindDescendantContextMenu(child);
            if (nested != null) return nested;
        }
        return null;
    }
}
