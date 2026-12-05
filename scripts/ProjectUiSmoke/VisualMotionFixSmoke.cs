using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;
using Wpf.Ui.Appearance;
using Button = Wpf.Ui.Controls.Button;

internal static partial class Program
{
    private static void CheckVisualMotionFix(string output)
    {
        foreach (var theme in new[] { "Light", "Dark" })
        {
            var root = Path.Combine(output, $"data-{theme}");
            AppPaths.OverrideDataDirectory(root);
            try
            {
                ApplyRenderTheme(theme);
                ApplicationAccentColorManager.Apply(Color.FromRgb(0x84, 0xC5, 0x67), ApplicationThemeManager.GetAppTheme());
                App.RefreshWindowThemes();
                CheckPinnedWorkspace(output, theme);
                CheckPinnedTestStatus(output, theme);
            }
            finally { AppPaths.OverrideDataDirectory(null); }
        }
    }

    private static void CheckPinnedWorkspace(string output, string theme)
    {
        const string alias = "USB Ethernet — Ballroom A control rack service uplink (temporary staging laptop)";
        var main = new MainViewModel(() =>
        [
            new() { Id = "11111111-1111-4111-8111-111111111111", Name = alias, AdapterType = "Ethernet",
                CurrentIp = "192.0.2.100", CurrentSubnet = "255.255.255.0", IsConnected = true },
            new() { Id = "22222222-2222-4222-8222-222222222222", Name = "Wi-Fi fixture", AdapterType = "Wireless80211",
                CurrentIp = "198.51.100.25", CurrentSubnet = "255.255.255.0", IsConnected = true }
        ]);
        var project = new ProjectViewModel(new FakeDialogs(), new FakeBrowser());
        project.DeviceEditor.Name = "Control panel";
        project.DeviceEditor.WebUrl = "https://192.0.2.20/control";
        project.DeviceEditor.Notes = string.Join(" ", Enumerable.Repeat("Synthetic field service notes.", 30));
        project.KeepDeviceCommand.Execute(null);
        var window = new MainWindow(main, project, (_, _, _) => throw new Exception("Unexpected network action."))
            { Width = 760, Height = 520, IsSidebarExpanded = false };
        window.Show(); Pump();
        try
        {
            var bar = (FrameworkElement)window.FindName("ProjectBar");
            var tabs = (TabControl)window.FindName("WorkspaceTabs");
            var header = (TabItem)tabs.Items[1];
            var profileScroll = (ScrollViewer)window.FindName("RightPanel");
            var heading = (TextBlock)window.FindName("AdapterHeading");
            if (heading.Text != alias || heading.TextWrapping != TextWrapping.Wrap || heading.TextTrimming != TextTrimming.None)
                throw new Exception("The complete adapter name is inaccessible with the sidebar collapsed.");
            Capture(window, Path.Combine(output, $"adapter-name-{theme}.png"));
            main.SelectedAdapter = main.Adapters[1];
            if (bar.Opacity != 1 || tabs.Opacity != 1 || profileScroll.Opacity != 1)
                throw new Exception("An adapter change hid controls in the first frame.");
            Pump();
            if (heading.Text != "Wi-Fi fixture") throw new Exception("The adapter heading kept the previous selection.");
            Capture(window, Path.Combine(output, $"adapter-switch-{theme}.png"));
            main.SelectedAdapter = main.Adapters[0];
            window.IsSidebarExpanded = true;
            tabs.SelectedIndex = 1; Pump();
            var directory = Descendants(window).OfType<DeviceDirectoryView>().Single();
            var details = (ScrollViewer)directory.FindName("DeviceDetailsViewport");
            var add = (Button)directory.FindName("NewDeviceButton");
            var tabY = header.TranslatePoint(new Point(), window).Y;
            var projectY = bar.TranslatePoint(new Point(), window).Y;
            Capture(window, Path.Combine(output, $"device-directory-{theme}.png"));
            Descendants(directory).OfType<Expander>().Single().IsExpanded = true;
            SettleDiagnostics(); details.ScrollToBottom(); Pump();
            var notes = Descendants(details).OfType<TextBlock>().Single(t => t.Text == project.SelectedDevice!.Notes);
            var notesBounds = notes.TransformToAncestor(details).TransformBounds(new Rect(0, 0, notes.ActualWidth, notes.ActualHeight));
            if (details.VerticalOffset <= 0 || header.TranslatePoint(new Point(), window).Y != tabY
                || bar.TranslatePoint(new Point(), window).Y != projectY
                || notesBounds.Top >= details.ActualHeight || notesBounds.Bottom <= 0
                || !header.IsVisible || !add.Focus())
                throw new Exception("Device details displaced the workspace header or removed the Add action.");
            AssertWorkspaceBounds(window, add);
            Capture(window, Path.Combine(output, $"device-details-{theme}.png"));

            var line = (FrameworkElement)header.Template.FindName("HeaderPresenter", header);
            MotionCue.Play(line, true);
            Pump();
            if (!DependencyPropertyHelper.GetValueSource(line, UIElement.OpacityProperty).IsAnimated
                || line.GetAnimationBaseValue(UIElement.OpacityProperty) is not 1d)
                throw new Exception($"The motion cue did not preserve its settled state. Loaded={line.IsLoaded}, opacity={line.Opacity}, base={line.GetAnimationBaseValue(UIElement.OpacityProperty)}.");
            MotionCue.Play(line, false);
            if (line.Opacity != 1 || DependencyPropertyHelper.GetValueSource(line, UIElement.OpacityProperty).IsAnimated)
                throw new Exception("Reduced motion left a running clock or dimmed the selected tab.");

            var adapter = main.SelectedAdapter!;
            var scanner = new IpScannerWindow(adapter, () => adapter) { Owner = window, Width = 720, Height = 460 };
            scanner.Show(); Pump();
            try { CheckScannerLayout(output, theme, scanner); }
            finally { scanner.Close(); Pump(); }
        }
        finally { window.Close(); Pump(); }
    }

    private static void CheckScannerLayout(string output, string theme, IpScannerWindow window)
    {
        var vm = (IpScannerViewModel)window.DataContext;
        vm.Results.Add(new() { IpAddress = "192.0.2.20", IsOnline = true, FoundBy = DiscoveryMethod.Icmp });
        vm.Results.Add(new() { IpAddress = "192.0.2.21", IsOnline = true, FoundBy = DiscoveryMethod.Icmp });
        var grid = Descendants(window).OfType<DataGrid>().Single();
        grid.SelectedIndex = 1; Pump();
        var start = Descendants(window).OfType<Button>().Single(b => ReferenceEquals(b.Command, vm.StartCommand));
        var fill = (SolidColorBrush)start.Background;
        var text = (SolidColorBrush)start.Foreground;
        var hover = (SolidColorBrush)start.MouseOverBackground;
        var pressed = (SolidColorBrush)start.PressedBackground;
        var pressedText = (SolidColorBrush)start.PressedForeground;
        if (PrimaryButtonContrast.Contrast(fill.Color, text.Color) < 4.5
            || PrimaryButtonContrast.Contrast(hover.Color, text.Color) < 4.5
            || PrimaryButtonContrast.Contrast(pressed.Color, pressedText.Color) < 4.5)
            throw new Exception("The simulated accent failed active button contrast.");
        Capture(window, Path.Combine(output, $"scanner-ready-{theme}.png"));

        double y = grid.TranslatePoint(new Point(), window).Y;
        double height = grid.ActualHeight;
        vm.IsScanning = true;
        vm.Total = 254;
        vm.Progress = 103;
        vm.StatusText = Loc.Format("Status.ScanProgress", 103, 254, 2);
        Pump();
        Capture(window, Path.Combine(output, $"scanner-running-{theme}.png"));
        var runningHeight = grid.ActualHeight;
        var runningY = grid.TranslatePoint(new Point(), window).Y;
        vm.IsScanning = false;
        vm.StatusText = Loc.Format("Scanner.DraftStaged", new string('A', 200));
        Pump();
        var status = (TextBlock)window.View.FindName("ScannerStatus");
        var tooltip = (ToolTip)status.ToolTip;
        tooltip.PlacementTarget = status;
        tooltip.IsOpen = true; Pump();
        if (status.Text != vm.StatusText || AutomationProperties.GetHelpText(status) != vm.StatusText
            || ((TextBlock)tooltip.Content).Text != vm.StatusText)
            throw new Exception("The complete scanner status is inaccessible.");
        tooltip.IsOpen = false; Pump();
        if (height < 110 || Math.Abs(runningHeight - height) > 1 || Math.Abs(runningY - y) > 1
            || Math.Abs(grid.ActualHeight - height) > 1 || grid.SelectedIndex != 1)
            throw new Exception($"Scanner changed result geometry or selection: ready {height:F1}, running {runningHeight:F1}, message {grid.ActualHeight:F1}.");
        Capture(window, Path.Combine(output, $"scanner-draft-{theme}.png"));
    }

    private static void CheckPinnedTestStatus(string output, string theme)
    {
        var fake = new DiagnosticsSurface();
        using var vm = new AdapterDiagnosticsViewModel(fake, new(fake));
        var window = new PingWindow(vm) { Width = 480, Height = 440 };
        window.Show();
        try
        {
            Until(() => vm.CanSelect && vm.Adapters.Count > 0);
            vm.SelectedAdapter = vm.Adapters[0];
            vm.Source = vm.Sources[0];
            vm.Target = "192.0.2.229";
            var run = vm.PingAsync(4);
            Until(() => fake.Sends == 1);
            var status = (TextBlock)window.View.FindName("RunStatus");
            Pump();
            if (status.Text != Loc.Get("Diagnostics.Pinging")) throw new Exception("The running status was not pinned.");
            AssertWorkspaceBounds(window, status);
            Capture(window, Path.Combine(output, $"test-running-{theme}.png"));
            vm.StopCommand.Execute(null); Pump();
            if (status.Text != Loc.Get("NetworkTests.Stopping")) throw new Exception("The stopping status was not pinned.");
            fake.Gate!.TrySetResult(new(0, "192.0.2.229", 2));
            Until(() => run.IsCompleted); run.GetAwaiter().GetResult(); Pump();
            if (!status.Text.StartsWith(Loc.Get("NetworkTests.Stopped"), StringComparison.Ordinal) || fake.Sends != 1)
                throw new Exception("Stop lost its final status or sent another fake echo.");
            AssertWorkspaceBounds(window, status);
            Capture(window, Path.Combine(output, $"test-stopped-{theme}.png"));
        }
        finally { window.Close(); Pump(); }
    }

}
