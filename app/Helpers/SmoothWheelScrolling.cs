using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace NetworkProfileManager.Helpers;

// Mouse-wheel scrolling glides instead of jumping. Stock WPF moves a pixel-scrolled
// ScrollViewer by WheelScrollLines x 16 units per wheel event, instantly, and ignores the
// wheel delta, so a notch is a visible step and a precision touchpad jumps on every report.
// Here each event moves the target by the same distance per 120-unit notch (proportional for
// smaller deltas) and the offset eases toward it. The handler runs on the innermost
// ScrollViewer during bubbling, so controls that handle the wheel first (ComboBox, the
// project tab strip) keep their behavior. Stock behavior remains when Windows client-area
// animation is off, in high contrast, with modifier keys held, and for item-based scrolling.
public static class SmoothWheelScrolling
{
    private const double LineHeight = 16;           // ScrollViewer's own line step
    private const double TimeConstant = 0.05;       // seconds; ~95 % of a notch in ~150 ms
    private const double SettleDistance = 0.5;
    private const double ForeignMoveTolerance = 1;

    private sealed class Glide { public double Position; public double Target; }

    private static readonly Dictionary<ScrollViewer, Glide> Active = new();
    private static TimeSpan _lastFrame;
    private static bool _registered;

    internal static Func<bool> IsEnabled = () => SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;

    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.MouseWheelEvent, new MouseWheelEventHandler(OnMouseWheel));
    }

    internal static bool IsGliding(ScrollViewer viewer) => Active.ContainsKey(viewer);

    internal static double TargetOf(ScrollViewer viewer) => Active.TryGetValue(viewer, out var glide) ? glide.Target : viewer.VerticalOffset;

    internal static double DistancePerNotch(int wheelScrollLines, double viewportHeight)
        => wheelScrollLines < 0 ? viewportHeight : wheelScrollLines * LineHeight;   // -1 = "one screen at a time"

    internal static double NextTarget(double from, int delta, double perNotch, double scrollableHeight)
        => Math.Clamp(from - delta / 120.0 * perNotch, 0, Math.Max(0, scrollableHeight));

    internal static double Step(double position, double target, double seconds)
    {
        double next = position + (target - position) * (1 - Math.Exp(-Math.Max(0, seconds) / TimeConstant));
        return Math.Abs(target - next) < SettleDistance ? target : next;
    }

    private static void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Handled || sender is not ScrollViewer viewer || e.Delta == 0) return;
        if (Keyboard.Modifiers != ModifierKeys.None || !IsEnabled() || !CanGlide(viewer))
        {
            Stop(viewer);
            return;
        }

        double target = NextTarget(TargetOf(viewer), e.Delta,
            DistancePerNotch(SystemParameters.WheelScrollLines, viewer.ViewportHeight), viewer.ScrollableHeight);
        e.Handled = true;   // stock OnMouseWheel also consumes the event at the innermost viewer
        if (!Active.TryGetValue(viewer, out var glide))
        {
            if (Math.Abs(target - viewer.VerticalOffset) < SettleDistance) return;   // already at that edge
            glide = new Glide { Position = viewer.VerticalOffset };
            Active.Add(viewer, glide);
            viewer.Unloaded += OnUnloaded;
            if (Active.Count == 1)
            {
                _lastFrame = TimeSpan.Zero;
                CompositionTarget.Rendering += OnRendering;
            }
        }
        glide.Target = target;
    }

    // Pixel offsets only: content scrolled by a plain presenter, or a virtualizing list set to Pixel.
    private static bool CanGlide(ScrollViewer viewer)
    {
        if (viewer.VerticalScrollBarVisibility == ScrollBarVisibility.Disabled || viewer.ScrollableHeight <= 0) return false;
        if (!viewer.CanContentScroll) return true;
        // A virtualizing panel honors ScrollUnit only while it virtualizes; otherwise offsets count items (or groups).
        return viewer.TemplatedParent is ItemsControl owner
            && viewer.Content is ItemsPresenter presenter
            && VisualTreeHelper.GetChildrenCount(presenter) > 0
            && VisualTreeHelper.GetChild(presenter, 0) is VirtualizingStackPanel
            && VirtualizingPanel.GetScrollUnit(owner) == ScrollUnit.Pixel
            && VirtualizingPanel.GetIsVirtualizing(owner)
            && (!owner.IsGrouping || VirtualizingPanel.GetIsVirtualizingWhenGrouping(owner));
    }

    private static void OnRendering(object? sender, EventArgs e)
    {
        var now = e is RenderingEventArgs rendering ? rendering.RenderingTime : TimeSpan.Zero;
        if (now == _lastFrame && now != TimeSpan.Zero) return;   // Rendering can repeat within one frame
        double seconds = _lastFrame == TimeSpan.Zero ? 1 / 60.0 : Math.Min((now - _lastFrame).TotalSeconds, 0.1);
        _lastFrame = now;
        foreach (var (viewer, glide) in Active.ToList()) Advance(viewer, glide, seconds);
    }

    private static void Advance(ScrollViewer viewer, Glide glide, double seconds)
    {
        // A scrollbar drag, keyboard scroll or BringIntoView moved it meanwhile: yield to that.
        if (Math.Abs(viewer.VerticalOffset - glide.Position) > ForeignMoveTolerance)
        {
            Stop(viewer);
            return;
        }
        glide.Target = Math.Clamp(glide.Target, 0, Math.Max(0, viewer.ScrollableHeight));
        glide.Position = Step(glide.Position, glide.Target, seconds);
        viewer.ScrollToVerticalOffset(glide.Position);
        if (glide.Position == glide.Target) Stop(viewer);
    }

    internal static void AdvanceForTest(ScrollViewer viewer, double seconds)
    {
        if (Active.TryGetValue(viewer, out var glide)) Advance(viewer, glide, seconds);
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e) => Stop((ScrollViewer)sender);

    internal static void Stop(ScrollViewer viewer)
    {
        if (!Active.Remove(viewer)) return;
        viewer.Unloaded -= OnUnloaded;
        if (Active.Count == 0) CompositionTarget.Rendering -= OnRendering;
    }
}
