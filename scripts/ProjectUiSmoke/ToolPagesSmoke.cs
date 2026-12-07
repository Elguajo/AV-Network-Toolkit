using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;
using Button = Wpf.Ui.Controls.Button;

internal static partial class Program
{
    private static void CheckToolPages(string output)
    {
        foreach (string theme in new[] { "Dark", "Light" })
        foreach (bool minimum in new[] { false, true })
        {
            ApplyRenderTheme(theme);
            string suffix = theme + (minimum ? "-minimum" : "-normal");
            AppPaths.OverrideDataDirectory(Path.Combine(output, suffix));
            try { ExerciseToolPages(output, suffix, minimum); }
            finally { AppPaths.OverrideDataDirectory(null); }
        }
    }

    private static void ExerciseToolPages(string output, string suffix, bool minimum)
    {
        var fake = new DiagnosticsSurface { Gate = null };
        var delay = new DiagnosticDelay { Pause = true };
        using var inline = new AdapterDiagnosticsViewModel(fake, new(fake), tcp: new(fake, fake), delay: delay.WaitAsync);
        var main = new MainViewModel(() =>
        [
            new() { Id = fake.Adapters[0].Id.ToString(), Name = "Ethernet fixture", AdapterType = "Ethernet",
                CurrentIp = "192.0.2.10", CurrentSubnet = "255.255.255.0", IsConnected = true }
        ], inline);
        var project = new ProjectViewModel(new FakeDialogs(), new FakeBrowser()) { ProjectName = "Tool page fixture" };
        var apply = new ApplyFixture();
        int linkLocalReads = 0;
        var linkLocal = new ProjectApplyViewModel(null, null, apply, apply, apply,
            _ =>
            {
                linkLocalReads++;
                return Task.FromResult<IReadOnlyList<ApplyAdapterIdentity>>([apply.Snapshot.Identity]);
            },
            () => Array.Empty<ProjectApplyRequest>(), apply, linkLocalTool: true);
        var receiver = new MdnsSurface();
        using var mdns = new MdnsDiscoveryViewModel(receiver, new MdnsDiscoverySession(receiver, receiver), receiver);
        var window = new MainWindow(main, project, linkLocalPageModel: () => linkLocal, mdnsPageModel: () => mdns)
            { Width = minimum ? 760 : 1200, Height = minimum ? 520 : 850 };
        window.Show(); Pump();
        var host = (Grid)window.FindName("ToolPageHost");
        var page = (FrameworkElement)window.FindName("ToolPage");
        var rail = (FrameworkElement)window.FindName("NavigationRail");
        var sidebar = (FrameworkElement)window.FindName("ProjectSidebar");
        var workspace = (FrameworkElement)window.FindName("WorkspaceSurface");
        var popOut = (Button)window.FindName("ToolPopOut");
        try
        {
            if (host.Children.Count != 0 || linkLocalReads != 0 || fake.Reads != 0)
                throw new Exception("Tool pages should be created only on first visit.");
            main.SelectedAdapter!.EditIp = "192.0.2.42";
            window.IsSidebarExpanded = false;

            T SelectPage<T>(string name, string titleKey, bool allowPopOut) where T : FrameworkElement
            {
                var button = (RadioButton)window.FindName(name);
                var peer = (ISelectionItemProvider)UIElementAutomationPeer.CreatePeerForElement(button)!.GetPattern(PatternInterface.SelectionItem);
                peer.Select(); Pump();
                if (!peer.IsSelected || !page.IsVisible || sidebar.IsVisible || workspace.IsVisible
                    || ((TextBlock)window.FindName("ToolPageTitle")).Text != Loc.Get(titleKey)
                    || popOut.IsVisible != allowPopOut || page.TranslatePoint(new Point(), rail).X - rail.ActualWidth > 13)
                    throw new Exception("Incorrect selection, layout or actions for " + name);
                if (allowPopOut) AssertDialogActionVisible(window, popOut);
                return host.Children.OfType<T>().Single(view => view.IsVisible);
            }

            var scanner = SelectPage<IpScannerView>("RailScanner", "Scanner.Title", true);
            var row = new ScanResult { IpAddress = "192.0.2.20", IsOnline = true };
            scanner.ViewModel.Results.Add(row);
            Descendants(scanner).OfType<DataGrid>().Single().SelectedItem = row;
            Pump();
            // AUD-04: WPF-UI 4.3.0's hidden compact-spin Flyout must not take the number's width.
            foreach (var box in Descendants(scanner).OfType<Wpf.Ui.Controls.NumberBox>())
            {
                var numberHost = (FrameworkElement)box.Template.FindName("PART_ContentHost", box);
                var text = new System.Windows.Media.FormattedText(box.Text, System.Globalization.CultureInfo.InvariantCulture, box.FlowDirection,
                    new System.Windows.Media.Typeface(box.FontFamily, box.FontStyle, box.FontWeight, box.FontStretch), box.FontSize, box.Foreground, 1.0);
                if (numberHost.ActualWidth < text.Width)
                    throw new Exception($"Scanner number '{box.Text}' is clipped: {numberHost.ActualWidth:N1} px for {text.Width:N1} px of text.");
            }
            Capture(window, Path.Combine(output, $"tool-scanner-{suffix}.png"));
            var stage = Descendants(scanner).OfType<Button>().Single(button => button.Command == scanner.ViewModel.StageIpCommand);
            DeviceClick(stage);
            AwaitUi(() => Descendants(window).OfType<Wpf.Ui.Controls.ContentDialog>().Any(dialog => dialog.IsVisible), "Embedded scanner review did not open.");
            SelectPage<ProjectApplyView>("RailLinkLocal", "LinkLocal.Title", false);
            AwaitUi(() => !Descendants(window).OfType<Wpf.Ui.Controls.ContentDialog>().Any(dialog => dialog.IsVisible), "Scanner review survived navigation.");
            if (main.SelectedAdapter.EditIp != "192.0.2.42" || linkLocal.SelectedAdapter != null || linkLocalReads != 1 || apply.Executed != 0)
                throw new Exception("Scanner changed a draft or Link-Local did more than read adapter facts.");
            Capture(window, Path.Combine(output, $"tool-link-local-{suffix}.png"));

            SelectPage<MdnsDiscoveryView>("RailMdns", "Mdns.Title", false);
            Until(() => mdns.Interfaces.Count != 0);
            if (receiver.Opened != 0 || mdns.SelectedInterface != null) throw new Exception("mDNS listened or selected a NIC on entry.");
            mdns.SelectedInterface = mdns.Interfaces[0];
            var listen = mdns.StartAsync(); Until(() => listen.IsCompleted); listen.GetAwaiter().GetResult();
            Capture(window, Path.Combine(output, $"tool-mdns-{suffix}.png"));

            var tests = (AdapterDiagnosticsViewModel)SelectPage<NetworkTestsView>("RailTests", "NetworkTests.Title", true).DataContext;
            if (fake.Sends != 0 || fake.Connects != 0 || tests.Source != null || !window.IsMdnsListening)
                throw new Exception("Tool selection generated traffic or stopped the existing listener.");
            tests.SelectedAdapter = tests.Adapters[0]; tests.Source = tests.Sources[0]; tests.Target = "192.0.2.229";
            tests.SelectedTest = tests.Presets.Single(preset => preset.Kind == DiagnosticTestKind.ContinuousPing);
            DeviceClick(popOut); Pump();
            var separate = window.OwnedWindows.OfType<PingWindow>().Single();
            var peerTests = (AdapterDiagnosticsViewModel)separate.DataContext;
            if (ReferenceEquals(tests, peerTests) || peerTests.Target != tests.Target || peerTests.Source != null || fake.Sends != 0)
                throw new Exception("Pop-out failed to copy the draft safely to a fresh diagnostics session.");
            separate.Close(); Pump();
            var run = tests.RunSelectedTestAsync(); Until(() => delay.Entered);
            Capture(window, Path.Combine(output, $"tool-tests-{suffix}.png"));

            ((RadioButton)window.FindName("RailProjects")).IsChecked = true; Pump();
            if (!workspace.IsVisible || !sidebar.IsVisible || page.IsVisible || !window.AreTestsRunning || !window.IsMdnsListening
                || !ReferenceEquals(window.Project, project) || main.SelectedAdapter.EditIp != "192.0.2.42")
                throw new Exception("Returning to Adapters lost sidebar, active work or draft state.");
            if (!ReferenceEquals(SelectPage<IpScannerView>("RailScanner", "Scanner.Title", true), scanner)
                || scanner.ViewModel.Results.Single() != row)
                throw new Exception("Returning to the scanner lost its rows.");
            window.IsSidebarExpanded = false;
            var toggleSidebar = window.InputBindings.OfType<KeyBinding>().Single(key => key.Key == Key.B && key.Modifiers == ModifierKeys.Control);
            toggleSidebar.Command.Execute(null); Pump();
            if (!sidebar.IsVisible || !workspace.IsVisible) throw new Exception("Ctrl+B did not return to the adapter sidebar.");
            window.Close(); Pump();
            Until(() => run.IsCompleted); run.GetAwaiter().GetResult();
            if (!receiver.Disposed || fake.Sends != 1) throw new Exception("Window close leaked the listener or continued sending.");
        }
        finally { if (window.IsVisible) window.Close(); Pump(); }
    }
}
