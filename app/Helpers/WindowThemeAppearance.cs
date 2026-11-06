using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace NetworkProfileManager.Helpers;

// Explicit dark palettes are opaque; their color must not depend on DWM's
// active/inactive Mica fallback. System/Light retain the existing backdrop.
internal static class WindowThemeAppearance
{
    private static bool _registered;
    private static ResourceDictionary? _blue;
    private static readonly DependencyProperty TrackedProperty = DependencyProperty.RegisterAttached(
        "Tracked", typeof(bool), typeof(WindowThemeAppearance), new PropertyMetadata(false));

    internal static bool IsFixedDark(string preference, ApplicationTheme theme) =>
        theme == ApplicationTheme.Dark && preference is "Dark" or "DarkBlue";

    internal static void Refresh()
    {
        if (Application.Current == null) return;
        if (!_registered)
        {
            EventManager.RegisterClassHandler(typeof(FluentWindow), FrameworkElement.LoadedEvent,
                new RoutedEventHandler(OnLoaded));
            _registered = true;
        }
        var dictionaries = Application.Current.Resources.MergedDictionaries;
        if (_blue != null) dictionaries.Remove(_blue);
        if (App.CurrentThemeName == "DarkBlue" && ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark)
        {
            _blue ??= new ResourceDictionary
            { Source = new Uri("pack://application:,,,/NetworkProfileManager;component/Themes/DarkBlue.xaml") };
            dictionaries.Add(_blue);
        }
        foreach (Window window in Application.Current.Windows)
            if (window is FluentWindow fluent) Apply(fluent);
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not FluentWindow window) return;
        if (!(bool)window.GetValue(TrackedProperty))
        {
            window.SetValue(TrackedProperty, true);
            window.StateChanged += OnStateChanged;
        }
        // Instance Loaded handlers in WPF-UI can still install their original
        // Mica fallback after a class handler. Apply after the full event route.
        Schedule(window);
    }

    private static void OnStateChanged(object? sender, EventArgs e)
    {
        if (sender is not FluentWindow window || window.WindowState == WindowState.Minimized) return;
        Schedule(window);
    }

    private static void Schedule(FluentWindow window)
    {
        // Let WPF/DWM finish loading/restoring; read the preference at execution.
        window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            if (window.IsVisible) Apply(window);
        }));
    }

    private static void Apply(FluentWindow window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return; // Loaded will apply it after HWND creation.
        var theme = ApplicationThemeManager.GetAppTheme();
        var fixedDark = IsFixedDark(App.CurrentThemeName, theme);
        var opaque = fixedDark || theme == ApplicationTheme.HighContrast;
        var backdrop = opaque ? WindowBackdropType.None : WindowBackdropType.Mica;
        // Keep the XAML backdrop preference intact. Changing that DP while a
        // nested window is loading rebuilds WPF-UI's WindowChrome reentrantly.
        // Update only the effective native backdrop, then its WPF surface.
        // HWND overloads do not add new Loaded handlers on every restore and
        // do not recursively reset backgrounds on this window's owned dialogs.
        WindowBackdrop.RemoveBackdrop(window);
        if (!opaque) WindowBackdrop.RemoveBackground(window);
        WindowBackdrop.ApplyBackdrop(handle, backdrop);
        WindowBackdrop.RemoveTitlebarBackground(window);
        // Reassert after WPF-UI's fallback/native update and preserve dynamic
        // resource ownership for subsequent palette and high-contrast changes.
        if (opaque) window.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "ApplicationBackgroundBrush");
    }
}
