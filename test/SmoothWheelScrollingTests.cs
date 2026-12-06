using System;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using NetworkProfileManager.Helpers;
using Xunit;

namespace NetworkProfileManager.Tests;

public class SmoothWheelScrollingTests
{
    private static readonly double Notch = SmoothWheelScrolling.DistancePerNotch(SystemParameters.WheelScrollLines, 200);

    [Fact]
    public void Target_moves_one_notch_per_120_units_and_stays_in_range()
    {
        Assert.Equal(48, SmoothWheelScrolling.NextTarget(0, -120, 48, 500));
        Assert.Equal(12, SmoothWheelScrolling.NextTarget(0, -30, 48, 500));   // precision touchpad report
        Assert.Equal(0, SmoothWheelScrolling.NextTarget(10, 120, 48, 500));
        Assert.Equal(500, SmoothWheelScrolling.NextTarget(490, -240, 48, 500));
        Assert.Equal(0, SmoothWheelScrolling.NextTarget(0, -120, 48, -1));
    }

    [Fact]
    public void Distance_per_notch_matches_stock_line_step_or_one_screen()
    {
        Assert.Equal(48, SmoothWheelScrolling.DistancePerNotch(3, 300));
        Assert.Equal(300, SmoothWheelScrolling.DistancePerNotch(-1, 300));
    }

    [Fact]
    public void Step_eases_toward_the_target_and_settles_exactly()
    {
        double position = 0;
        int frames = 0;
        while (position != 48 && frames < 100) { position = SmoothWheelScrolling.Step(position, 48, 1 / 60.0); frames++; }
        Assert.Equal(48, position);
        Assert.InRange(frames, 4, 20);   // visibly animated, done well under a third of a second
        Assert.Equal(10, SmoothWheelScrolling.Step(10, 48, 0));
    }

    [Fact]
    public void Wheel_glides_instead_of_jumping() => RunSta(() =>
    {
        var (viewer, content) = PixelViewer();
        Wheel(content, -120);

        viewer.UpdateLayout();
        Assert.Equal(0, viewer.VerticalOffset);   // stock OnMouseWheel did not also scroll
        Assert.True(SmoothWheelScrolling.IsGliding(viewer));
        Assert.Equal(Notch, SmoothWheelScrolling.TargetOf(viewer));

        Wheel(content, -120);
        Assert.Equal(2 * Notch, SmoothWheelScrolling.TargetOf(viewer));

        Drive(viewer);
        Assert.Equal(2 * Notch, viewer.VerticalOffset);
        Assert.False(SmoothWheelScrolling.IsGliding(viewer));
    });

    [Fact]
    public void Disabled_animation_keeps_stock_scrolling() => RunSta(() =>
    {
        var previous = SmoothWheelScrolling.IsEnabled;
        SmoothWheelScrolling.IsEnabled = () => false;
        try
        {
            var (viewer, content) = PixelViewer();
            Wheel(content, -120);
            viewer.UpdateLayout();
            Assert.False(SmoothWheelScrolling.IsGliding(viewer));
            Assert.Equal(SystemParameters.WheelScrollLines * 16.0, viewer.VerticalOffset);
        }
        finally { SmoothWheelScrolling.IsEnabled = previous; }
    });

    [Fact]
    public void Another_scroll_source_takes_over_the_glide() => RunSta(() =>
    {
        var (viewer, content) = PixelViewer();
        Wheel(content, -120);
        viewer.ScrollToVerticalOffset(300);   // scrollbar drag, keyboard or BringIntoView
        viewer.UpdateLayout();
        SmoothWheelScrolling.AdvanceForTest(viewer, 1 / 60.0);
        viewer.UpdateLayout();
        Assert.False(SmoothWheelScrolling.IsGliding(viewer));
        Assert.Equal(300, viewer.VerticalOffset);
    });

    [Fact]
    public void Wheel_already_handled_inside_is_left_alone() => RunSta(() =>
    {
        var (viewer, content) = PixelViewer();
        content.MouseWheel += (_, e) => e.Handled = true;   // e.g. a control that uses the wheel itself
        Wheel(content, -120);
        Assert.False(SmoothWheelScrolling.IsGliding(viewer));
    });

    [Fact]
    public void Modifier_free_wheel_at_the_top_edge_does_not_start_a_glide() => RunSta(() =>
    {
        var (viewer, content) = PixelViewer();
        Wheel(content, 120);
        Assert.False(SmoothWheelScrolling.IsGliding(viewer));
        Assert.Equal(0, viewer.VerticalOffset);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Pixel_unit_lists_glide_in_pixels(bool grouped) => RunSta(() =>
    {
        var list = List(grouped);
        VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        if (grouped) VirtualizingPanel.SetIsVirtualizingWhenGrouping(list, true);
        var viewer = Layout(list);
        Assert.True(viewer.ExtentHeight > 100, $"extent {viewer.ExtentHeight} is not in pixels");

        Wheel(ItemIn(list), -120);
        Assert.True(SmoothWheelScrolling.IsGliding(viewer));
        Drive(viewer);
        Assert.Equal(Notch, viewer.VerticalOffset, 3);
    });

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]    // grouping without IsVirtualizingWhenGrouping scrolls by group
    public void Item_unit_lists_keep_stock_scrolling(bool grouped, bool pixelUnit) => RunSta(() =>
    {
        var list = List(grouped);
        if (pixelUnit) VirtualizingPanel.SetScrollUnit(list, ScrollUnit.Pixel);
        var viewer = Layout(list);
        Wheel(ItemIn(list), -120);
        Assert.False(SmoothWheelScrolling.IsGliding(viewer));
    });

    private static (ScrollViewer, FrameworkElement) PixelViewer()
    {
        var content = new Border { Height = 2000, Width = 100 };
        var viewer = new ScrollViewer { Content = content, Height = 200, Width = 120, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Layout(viewer);
        return (viewer, content);
    }

    private static ListBox List(bool grouped)
    {
        var items = Enumerable.Range(0, 100).Select(i => new Row { Name = $"Item {i}", Group = i < 50 ? "A" : "B" }).ToList();
        // The stock ListBox shape; the test host has no theme assembly to supply it.
        var list = new ListBox { Height = 200, Width = 160, Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse(
            "<ControlTemplate TargetType='ListBox' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>" +
            "<ScrollViewer Focusable='False'><ItemsPresenter/></ScrollViewer></ControlTemplate>") };
        ScrollViewer.SetCanContentScroll(list, true);
        list.ItemTemplate = new DataTemplate { VisualTree = Factory() };
        if (grouped)
        {
            var view = new ListCollectionView(items);
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(Row.Group)));
            list.ItemsSource = view;
            list.GroupStyle.Add(new GroupStyle());
        }
        else list.ItemsSource = items;
        return list;

        static FrameworkElementFactory Factory()
        {
            var text = new FrameworkElementFactory(typeof(TextBlock));
            text.SetBinding(TextBlock.TextProperty, new Binding(nameof(Row.Name)));
            text.SetValue(FrameworkElement.HeightProperty, 24.0);
            return text;
        }
    }

    private static ScrollViewer Layout(FrameworkElement element)
    {
        element.ApplyTemplate();
        element.Measure(new Size(400, 400));
        element.Arrange(new Rect(element.DesiredSize));
        element.UpdateLayout();
        return element as ScrollViewer ?? FindChild<ScrollViewer>(element)
            ?? throw new InvalidOperationException($"no ScrollViewer; template {(element as Control)?.Template != null}, children {System.Windows.Media.VisualTreeHelper.GetChildrenCount(element)}");
    }

    private static FrameworkElement ItemIn(ListBox list) => (FrameworkElement)list.ItemContainerGenerator.ContainerFromIndex(0);

    private static void Wheel(UIElement target, int delta)
        => target.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = UIElement.MouseWheelEvent });

    private static void Drive(ScrollViewer viewer)
    {
        for (int i = 0; i < 120 && SmoothWheelScrolling.IsGliding(viewer); i++)
        {
            SmoothWheelScrolling.AdvanceForTest(viewer, 1 / 60.0);
            viewer.UpdateLayout();
        }
        Assert.False(SmoothWheelScrolling.IsGliding(viewer));
    }

    private static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is T found) return found;
            if (FindChild<T>(child) is { } nested) return nested;
        }
        return null;
    }

    private static void RunSta(Action body)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            var previous = SmoothWheelScrolling.IsEnabled;
            SmoothWheelScrolling.IsEnabled = () => true;
            try
            {
                SmoothWheelScrolling.Register();
                body();
            }
            catch (Exception ex) { failure = ExceptionDispatchInfo.Capture(ex); }
            finally { SmoothWheelScrolling.IsEnabled = previous; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }

    private sealed class Row
    {
        public string Name { get; set; } = "";
        public string Group { get; set; } = "";
    }
}
