using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;
using Wpf.Ui.Controls;
using Button = Wpf.Ui.Controls.Button;

internal static partial class Program
{
    private static void CheckProfessionalAuditFixes(string output)
    {
        foreach (var theme in new[] { "Dark", "Light" })
        foreach (bool minimum in new[] { false, true })
        {
            ApplyRenderTheme(theme);
            string suffix = theme + (minimum ? "-minimum" : "-normal");
            var root = Path.Combine(output, Guid.NewGuid().ToString("N"));
            AppPaths.OverrideDataDirectory(root);
            try
            {
                var settings = Path.Combine(root, "scanner_settings.json");
                File.WriteAllText(settings, "{\"FutureKey\":42}");
                var browser = new FakeBrowser();
                var dialogs = new FakeDialogs { Open = true };
                var project = new ProjectViewModel(dialogs, browser);
                var profile = new ProjectProfileEditor { Name = "Panel network" };
                if (!project.TryStoreProfile(profile)) throw new Exception("Project profile setup failed.");
                project.DeviceEditor.Name = "Test panel";
                project.DeviceEditor.WebUrl = "https://192.0.2.20:8443/panel";
                project.DeviceEditor.Ip = "192.0.2.21";
                project.DeviceEditor.ProfileId = project.Profiles[0].Id;
                project.KeepDeviceCommand.Execute(null);
                var fake = new DiagnosticsSurface();
                using var diagnostics = new AdapterDiagnosticsViewModel(fake, new(fake), tcp: new(fake, fake));
                var vm = new MainViewModel(() =>
                [
                    new() { Id = "11111111-1111-4111-8111-111111111111", Name = "Ethernet fixture", AdapterType = "Ethernet",
                        CurrentIp = "192.0.2.100", CurrentSubnet = "255.255.254.0", IsConnected = true },
                    new() { Id = "22222222-2222-4222-8222-222222222222", Name = "Wi-Fi fixture", AdapterType = "Wireless80211",
                        CurrentIp = "198.51.100.25", CurrentSubnet = "255.255.255.0", IsDhcp = true, IsConnected = true }
                ], diagnostics);
                var main = new MainWindow(vm, project, (_, _, _) => throw new Exception("Unexpected network action."))
                    { Width = minimum ? 760 : 1200, Height = minimum ? 520 : 850 };
                main.Show(); Pump();
                try
                {
                    var rail = (RadioButton)main.FindName("RailScanner");
                    rail.IsChecked = true; Pump();
                    if (main.OwnedWindows.OfType<IpScannerWindow>().Any()) throw new Exception("The rail opened a scanner window.");
                    var scannerPage = Descendants(main).OfType<IpScannerView>().Single(view => view.IsVisible);
                    DeviceClick((Button)main.FindName("ToolPopOut")); Pump();
                    var scanner = main.OwnedWindows.OfType<IpScannerWindow>().Single();
                    if (ReferenceEquals(scanner.DataContext, scannerPage.DataContext)) throw new Exception("Scanner surfaces share operation state.");
                    scanner.Width = minimum ? 720 : 980;
                    scanner.Height = minimum ? 460 : 640;
                    Pump();
                    CheckScannerActions(output, suffix, scanner, vm, project, dialogs);
                    if (Directory.GetFiles(root, "*.bak").Length != 1 || !File.ReadAllText(settings).Contains("FutureKey"))
                        throw new Exception("Scanner did not save one coalesced preference snapshot while preserving unknown fields.");

                    ((RadioButton)main.FindName("RailProjects")).IsChecked = true; Pump();
                    vm.SelectedAdapter = null;
                    ((TabControl)main.FindName("WorkspaceTabs")).SelectedIndex = 1;
                    Pump();
                    if (!((FrameworkElement)main.FindName("NewProject")).IsVisible || !((FrameworkElement)main.FindName("ProjectMore")).IsVisible)
                        throw new Exception("Project actions are inaccessible without a network adapter.");
                    var open = Descendants(main).OfType<Button>().Single(b => b.Command == project.OpenDeviceCommand && b.IsVisible);
                    var apply = Descendants(main).OfType<Button>().Single(b => b.Command == project.ApplyAndOpenCommand && b.IsVisible);
                    if (!open.IsEnabled || apply.IsEnabled) throw new Exception("Open and Apply & Open did not distinguish a missing adapter.");
                    DeviceClick(open);
                    if (browser.Opened != 1) throw new Exception("Open-only failed without an adapter.");
                    Capture(main, Path.Combine(output, $"project-no-adapter-{suffix}.png"));

                    var railTests = (RadioButton)main.FindName("RailTests");
                    if (!railTests.IsEnabled) throw new Exception("Network tests depend on the main adapter selection.");
                    railTests.IsChecked = true; Pump();
                    DeviceClick((Button)main.FindName("ToolPopOut")); Pump();
                    var independent = main.OwnedWindows.OfType<PingWindow>().Single();
                    if (((AdapterDiagnosticsViewModel)independent.DataContext).Source != null || fake.Sends != 0 || fake.Connects != 0)
                        throw new Exception("Opening independent tests selected a source or sent traffic.");
                    independent.Close(); Pump();
                    ((RadioButton)main.FindName("RailProjects")).IsChecked = true; Pump();

                    var test = Descendants(main).OfType<Button>().Single(b => b.Content?.ToString() == Loc.Get("Uxs.TestDevice") && b.IsVisible);
                    DeviceClick(test); Pump();
                    var testWindow = main.OwnedWindows.OfType<PingWindow>().Single();
                    var peer = (AdapterDiagnosticsViewModel)testWindow.DataContext;
                    if (peer.Target != "192.0.2.20" || peer.Port != "8443" || !peer.IsTcp || peer.Source != null
                        || fake.Sends != 0 || fake.Connects != 0 || browser.Opened != 1)
                        throw new Exception("Device test did not stage the URL host/port without side effects.");
                    Capture(testWindow, Path.Combine(output, $"device-test-draft-{suffix}.png"));
                    testWindow.Close(); Pump();

                    var recent = new ProjectDialogs(main);
                    for (int i = 0; i < 7; i++) recent.RememberProject(Path.Combine(root, $"fixture-{i}.avnet.json"));
                    var previous = recent.ReadRecentProjects()[2];
                    recent.RememberProject(previous);
                    if (recent.ReadRecentProjects().Count != 5 || recent.ReadRecentProjects()[0] != previous)
                        throw new Exception("Recent projects did not bound or reorder local paths.");
                    recent.ClearRecentProjects();
                    if (recent.ReadRecentProjects().Count != 0) throw new Exception("Recent projects did not clear.");
                }
                finally { main.Close(); Pump(); }
            }
            finally { AppPaths.OverrideDataDirectory(null); }
        }
    }

    private static void CheckScannerActions(string output, string suffix, IpScannerWindow scanner, MainViewModel vm,
        ProjectViewModel project, FakeDialogs dialogs)
    {
        try
        {
            var model = (IpScannerViewModel)scanner.DataContext;
            var ethernet = vm.Adapters[0];
            var wifi = vm.Adapters[1];
            var grid = Descendants(scanner).OfType<System.Windows.Controls.DataGrid>().Single();
            var draft = Descendants(scanner).OfType<Button>().Single(b => b.Command == model.StageIpCommand);
            var copy = Descendants(scanner).OfType<Button>().Single(b => b.Content?.ToString() == Loc.Get("Scanner.CopyIp"));
            if (model.StartIp != "192.0.2.1" || model.EndIp != "192.0.3.254" || model.RangeSummary != Loc.Format("Scanner.RangeCount", 510)
                || draft.IsEnabled || copy.IsEnabled)
                throw new Exception("Scanner startup range or empty selection is incorrect.");

            var row = new ScanResult { IpAddress = "192.0.2.20", IsOnline = true, HostName = "fixture-panel", FoundBy = DiscoveryMethod.Icmp };
            model.Results.Add(row);
            grid.SelectedItem = row; Pump();
            if (!draft.IsEnabled || !copy.IsEnabled || !ReferenceEquals(draft.CommandParameter, row))
                throw new Exception("Selection did not reach the scanner actions.");
            grid.SelectedItem = null; Pump();
            if (draft.IsEnabled || copy.IsEnabled) throw new Exception("Scanner kept an actionable stale selection.");
            grid.SelectedItem = row; Pump();
            if (grid.ActualHeight < 110 || grid.Columns.Any(column => column.ActualWidth + 1 < column.MinWidth))
                throw new Exception("Scanner results lost readable column widths or minimum table space.");
            Capture(scanner, Path.Combine(output, $"scanner-{suffix}.png"));

            var add = Descendants(scanner).OfType<Button>().Single(b => b.Content?.ToString() == Loc.Get("Uxs.AddDiscoveredDevice"));
            int deviceCount = project.Devices.Count;
            WithDeviceModal(scanner, add, dialogs, modal =>
            {
                if (modal.Draft.Ip != row.IpAddress || modal.Draft.Name != row.HostName || modal.Draft.WebUrl.Length != 0)
                    throw new Exception("Scanner did not stage the selected row in an editable device draft.");
                Capture(modal, Path.Combine(output, $"scanner-device-draft-{suffix}.png"));
            });
            if (project.Devices.Count != deviceCount || project.HasProfileDraft)
                throw new Exception("Cancelled device draft changed the project or opened a computer IP draft.");

            var originalDevice = project.SelectedDevice;
            WithDeviceModal(scanner, add, dialogs, modal =>
            {
                DeviceClick((Button)modal.FindName("UseDiscoveredHttps"));
                if (modal.Draft.WebUrl != "https://192.0.2.20/") throw new Exception("Discovered IP could not fill the web URL.");
                modal.Draft.WebUrl += "control";
                grid.SelectedItem = null; Pump();
                DeviceClick((Button)modal.FindName("KeepButton"));
            });
            if (project.Devices.Count != deviceCount + 1 || project.SelectedDevice?.Ip != row.IpAddress
                || project.HasProfileDraft)
                throw new Exception("Saving the device draft lost its original IP or opened a computer IP draft.");
            project.SelectedDevice = originalDevice;
            grid.SelectedItem = row; Pump();

            int profiles = project.Profiles.Count;
            foreach (var action in new[] { "cancel", "switch", "confirm" })
            {
                DeviceClick(draft);
                AwaitUi(() => Descendants(scanner).OfType<ContentDialog>().Any(d => d.IsVisible), "Draft review did not open.");
                var dialog = Descendants(scanner).OfType<ContentDialog>().Single(d => d.IsVisible);
                var cancel = Descendants(dialog).OfType<Button>().Single(b => b.Content?.ToString() == Loc.Get("Common.Cancel"));
                var confirm = Descendants(dialog).OfType<Button>().Single(b => b.Content?.ToString() == Loc.Get("Scanner.StageConfirm"));
                if (dialog.DefaultButton != ContentDialogButton.Close || Keyboard.FocusedElement != cancel)
                    throw new Exception("Draft review must start on Cancel.");
                AssertDialogActionVisible(scanner, confirm);
                if (action == "cancel") Capture(scanner, Path.Combine(output, $"scanner-review-{suffix}.png"));
                if (action == "switch") vm.SelectedAdapter = wifi;
                DeviceClick(action == "cancel" ? cancel : confirm);
                AwaitUi(() => !dialog.IsVisible, "Draft review did not close.");
                Pump();
                // ADR-085: Fill draft opens the profile editor for a new static profile; it never applies.
                if (project.HasProfileDraft != (action == "confirm") || ethernet.Info.CurrentIp != "192.0.2.100"
                    || wifi.Info.CurrentIp != "198.51.100.25" || project.Profiles.Count != profiles)
                    throw new Exception("Scanner applied, retargeted or opened a draft without consent.");
                if (action == "switch" && model.StatusText != Loc.Get("Scanner.DraftTargetChanged"))
                    throw new Exception("Target change was not explained.");
                if (action == "confirm")
                {
                    var opened = project.ProfileDraft!;
                    if (!project.ProfileDraftIsNew || opened.Name != "" || opened.Mode != "static" || opened.Address != row.IpAddress
                        || opened.Prefix != "23" || opened.Gateway != "" || opened.DnsMode != "leave-unchanged")
                        throw new Exception("Fill draft did not open a new static profile with the device address on the adapter prefix.");
                    if (model.StatusText != Loc.Format("Scanner.DraftStaged", ethernet.Name))
                        throw new Exception("Scanner did not report that only a profile draft opened.");
                    if (!project.CancelProfileDraft()) throw new Exception("An untouched scanner draft asked before closing.");
                }
                vm.SelectedAdapter = ethernet;
            }

            model.StartIp = "1"; model.StartIp = "19"; model.StartIp = "192.0.2.8";
            model.UseSubnetCommand.Execute(null);
            if (model.StartIp != "192.0.2.1" || model.EndIp != "192.0.3.254")
                throw new Exception("Use adapter range did not replace the custom draft.");
        }
        finally { scanner.Close(); Pump(); }
    }
}
