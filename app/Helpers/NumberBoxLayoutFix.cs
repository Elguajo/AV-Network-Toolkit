using System.Windows;
using Wpf.Ui.Controls;

namespace NetworkProfileManager.Helpers;

// AUD-04: WPF-UI 4.3.0 added a Compact spin-button mode. Its closed Flyout stays in the
// NumberBox template's button row and takes about 20 px from the text even in Inline mode,
// which clipped the scanner's Timeout and Threads values ("1000" showed as "10"). Collapse
// that part unless the box uses Compact mode, giving the text the width it had in 4.2.0.
// Remove when WPF-UI collapses the part itself.
internal static class NumberBoxLayoutFix
{
    private const string CompactFlyout = "PART_CompactIncrementDecrementFlyout";
    private static bool _registered;

    internal static void Register()
    {
        if (_registered) return;
        _registered = true;
        EventManager.RegisterClassHandler(typeof(NumberBox), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnLoaded));
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is NumberBox box) Apply(box);
    }

    internal static void Apply(NumberBox box)
    {
        if (box.SpinButtonPlacementMode == NumberBoxSpinButtonPlacementMode.Compact) return;
        if (box.Template?.FindName(CompactFlyout, box) is UIElement flyout && flyout.Visibility != Visibility.Collapsed)
            flyout.Visibility = Visibility.Collapsed;
    }
}
