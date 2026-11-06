using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

internal static partial class Program
{
    private static void CheckThemePalettes(string output)
    {
        var fixture = Path.Combine(output, "palette-fixture");
        AppPaths.OverrideDataDirectory(fixture);
        var originalPreference = App.CurrentThemeName;
        var windows = new List<Window>();
        try
        {
            var main = new MainViewModel(() => new()
            {
                new() { Id = "11111111-1111-4111-8111-111111111111", Name = "Ethernet", AdapterType = "Ethernet",
                    CurrentIp = "192.0.2.100", CurrentSubnet = "255.255.255.0", IsConnected = true }
            });
            var project = new ProjectViewModel(new FakeDialogs(), new FakeBrowser());
            var root = new MainWindow(main, project) { Width = 1200, Height = 850 };
            windows.Add(root); root.Show(); Pump();
            var manager = new ProjectWindow(project) { Owner = root };
            windows.Add(manager); manager.Show(); Pump();
            var settings = new ThemeSettingsWindow { Owner = manager };
            windows.Add(settings); settings.Show(); Pump();
            var selector = (ComboBox)settings.FindName("CmbTheme");
            if (selector.Items.OfType<ComboBoxItem>().Count(i => (string)i.Tag == "DarkBlue") != 1)
                throw new Exception("Settings did not expose the separate blue palette.");
            Color? black = null, blue = null;
            foreach (var preference in new[] { "Dark", "DarkBlue", "Dark", "DarkBlue", "Light", "System" })
            {
                selector.SelectedItem = selector.Items.OfType<ComboBoxItem>().Single(i => (string)i.Tag == preference); Pump();
                if (App.CurrentThemeName != preference || AppSettingsStore.Get("Theme") != preference)
                    throw new Exception("Settings did not retain the selected theme in the existing preference store.");
                var theme = ApplicationThemeManager.GetAppTheme();
                var fixedDark = WindowThemeAppearance.IsFixedDark(preference, theme);
                foreach (var window in windows) AssertPaletteWindow((FluentWindow)window, fixedDark);
                if (preference == "Dark") black = ((SolidColorBrush)root.Background).Color;
                if (preference == "DarkBlue") blue = ((SolidColorBrush)root.Background).Color;
                if (fixedDark)
                {
                    var before = ((SolidColorBrush)root.Background).Color;
                    root.WindowState = WindowState.Minimized; Pump();
                    root.WindowState = WindowState.Normal; root.Activate(); Pump();
                    if (((SolidColorBrush)root.Background).Color != before)
                        throw new Exception("Minimize/restore changed the chosen opaque palette.");
                    foreach (var window in windows) AssertPaletteWindow((FluentWindow)window, true);
                    root.Width = 1200; root.Height = 850; Pump();
                    Capture(root, Path.Combine(output, $"palette-{preference}-1200.png"));
                    CaptureToolbar((FrameworkElement)root.FindName("ProjectBar"), root,
                        Path.Combine(output, $"palette-project-bar-{preference}-1200.png"));
                    root.Width = 760; root.Height = 520; Pump();
                    Capture(root, Path.Combine(output, $"palette-{preference}-760.png"));
                    CaptureToolbar((FrameworkElement)root.FindName("ProjectBar"), root,
                        Path.Combine(output, $"palette-project-bar-{preference}-760.png"));
                    settings.Activate(); Pump();
                    Capture(settings, Path.Combine(output, $"palette-settings-{preference}.png"));
                    var close = Descendants(settings).OfType<Wpf.Ui.Controls.Button>().Single(b => b.IsCancel);
                    AssertWorkspaceBounds(settings, selector); AssertWorkspaceBounds(settings, close);
                    var fresh = new ProjectWindow(project) { Owner = settings };
                    windows.Add(fresh); fresh.Show(); Pump();
                    AssertPaletteWindow(fresh, true);
                    fresh.Close(); windows.Remove(fresh);
                }
                else
                {
                    root.WindowState = WindowState.Minimized; Pump();
                    root.WindowState = WindowState.Normal; root.Activate(); Pump();
                    AssertWindowTheme(root, theme == ApplicationTheme.Light ? "Light" : "Dark");
                    if (((SolidColorBrush)root.Background).Color.A != 0)
                        throw new Exception("Light/System retained an opaque dark palette after restore.");
                    if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621)
                        && (DwmGetWindowAttribute(new WindowInteropHelper(root).Handle, 38, out var restoredBackdrop, sizeof(int)) != 0
                            || restoredBackdrop != 2))
                        throw new Exception("Light/System did not renew the native Mica backdrop after restore.");
                    if (preference == "Light" && ((SolidColorBrush)Application.Current.FindResource("ApplicationBackgroundBrush")).Color.B < 128)
                        throw new Exception("Blue resources leaked into Light.");
                }
            }
            if (black == blue || black is not { A: 255 } || blue is not { A: 255 } || blue.Value.B <= blue.Value.R)
                throw new Exception("Black and Blue were not distinct opaque palettes.");
            // High contrast wins over a retained Blue preference. No OS setting changes.
            App.ApplyTheme("DarkBlue");
            ApplicationThemeManager.Apply(ApplicationTheme.HighContrast, WindowBackdropType.None, updateAccent: false);
            App.RefreshWindowThemes(); Pump();
            foreach (var window in windows) AssertPaletteWindow((FluentWindow)window, true);
            if (((SolidColorBrush)Application.Current.FindResource("ApplicationBackgroundBrush")).Color == blue)
                throw new Exception("Blue resources overrode high contrast.");
            App.ApplyTheme("DarkBlue"); Pump();
            if (((SolidColorBrush)root.Background).Color != blue)
                throw new Exception("Leaving high contrast failed to restore the selected Blue palette.");
            File.WriteAllText(Path.Combine(output, "palette-results.txt"),
                $"PASS: Black={black}, Blue={blue}; actual settings/persistence, current/fresh nested windows, minimize/restore, Light/System/high-contrast transitions; no OS network or theme changes.");
        }
        finally
        {
            foreach (var window in windows.AsEnumerable().Reverse()) window.Close();
            App.ApplyTheme(originalPreference);
            AppPaths.OverrideDataDirectory(null);
        }
    }

    private static void AssertPaletteWindow(FluentWindow window, bool opaque)
    {
        if (!opaque) return;
        var expected = ((SolidColorBrush)Application.Current.FindResource("ApplicationBackgroundBrush")).Color;
        if (window.Background is not SolidColorBrush brush || brush.Color != expected || brush.Color.A != 255)
            throw new Exception("Window has a stale or transparent palette: " + window.GetType().Name);
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22621))
        {
            var result = DwmGetWindowAttribute(new WindowInteropHelper(window).Handle, 38, out var backdrop, sizeof(int));
            if (result != 0 || backdrop != 1)
                throw new Exception($"Opaque palette retained a native system backdrop: {result}/{backdrop}.");
        }
    }
}
