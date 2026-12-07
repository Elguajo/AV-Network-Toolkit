using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

namespace NetworkProfileManager;

// UI-TOOL-PAGES-01: the rail's tools open as full-width pages inside the main window. Each page is
// created on its first visit. A running operation continues when the user returns to Adapters.
public partial class MainWindow
{
    internal enum ToolPageKind { None, LinkLocal, Scanner, Mdns, Tests }

    private readonly Func<ProjectApplyViewModel> _createLinkLocalPageModel;
    private readonly Func<MdnsDiscoveryViewModel> _createMdnsPageModel;
    private ToolPageKind _toolPage;
    private ProjectApplyView? _linkLocalPage;
    private IpScannerView? _scannerPage;
    private MdnsDiscoveryView? _mdnsPage;
    private NetworkTestsView? _testsPage;

    private void InitializeToolPages()
    {
        // UI Automation can select a radio item without raising Click.
        foreach (var location in new[] { RailProjects, RailLinkLocal, RailScanner, RailMdns, RailTests })
            location.Checked += RailLocationChecked;
        Closed += (_, _) => ShutdownToolPages();
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible && _testsPage?.DataContext is AdapterDiagnosticsViewModel { CanStop: true } tests)
                tests.StopCommand.Execute(null);
        };
    }

    private void RailLocationChecked(object sender, RoutedEventArgs e)
    {
        var kind = sender == RailLinkLocal ? ToolPageKind.LinkLocal
            : sender == RailScanner ? ToolPageKind.Scanner
            : sender == RailMdns ? ToolPageKind.Mdns
            : sender == RailTests ? ToolPageKind.Tests
            : ToolPageKind.None;
        if (_toolPage == kind) return;
        if (kind == ToolPageKind.None) IsSidebarExpanded = true;
        ShowToolPage(kind);
    }

    // The selected Adapters button also reveals a sidebar collapsed on the workspace.
    private void ProjectsPageClick(object sender, RoutedEventArgs e) => IsSidebarExpanded = true;

    private void ShowToolPage(ToolPageKind kind)
    {
        _toolPage = kind;
        RailProjects.IsChecked = kind == ToolPageKind.None;
        RailLinkLocal.IsChecked = kind == ToolPageKind.LinkLocal;
        RailScanner.IsChecked = kind == ToolPageKind.Scanner;
        RailMdns.IsChecked = kind == ToolPageKind.Mdns;
        RailTests.IsChecked = kind == ToolPageKind.Tests;

        if (kind == ToolPageKind.None)
        {
            ToolPage.Visibility = Visibility.Collapsed;
            WorkspaceSurface.Visibility = Visibility.Visible;
            UpdateSidebarLayout();
            return;
        }

        var page = EnsureToolPage(kind);
        foreach (UIElement child in ToolPageHost.Children)
            child.Visibility = ReferenceEquals(child, page) ? Visibility.Visible : Visibility.Collapsed;
        ToolPageTitle.SetResourceReference(TextBlock.TextProperty, kind switch
        {
            ToolPageKind.LinkLocal => "LinkLocal.Title",
            ToolPageKind.Scanner => "Scanner.Title",
            ToolPageKind.Mdns => "Mdns.Title",
            _ => "NetworkTests.Title"
        });
        // Scanner and tests may run several copies; mDNS and Link-Local stay single (one listener, one adapter change).
        ToolPopOut.Visibility = kind is ToolPageKind.Scanner or ToolPageKind.Tests ? Visibility.Visible : Visibility.Collapsed;
        WorkspaceSurface.Visibility = Visibility.Collapsed;
        ToolPage.Visibility = Visibility.Visible;
        UpdateSidebarLayout();
    }

    private FrameworkElement EnsureToolPage(ToolPageKind kind)
    {
        var main = DataContext as MainViewModel;
        switch (kind)
        {
            case ToolPageKind.LinkLocal:
                if (_linkLocalPage == null)
                {
                    var vm = _createLinkLocalPageModel();
                    _linkLocalPage = AddToolPage(new ProjectApplyView { DataContext = vm }, vm.RefreshAsync);
                }
                return _linkLocalPage;
            case ToolPageKind.Scanner:
                // Replacing a running scanner would discard active work.
                if (_scannerPage != null && main != null && !ReferenceEquals(_scannerPage.Adapter, main.SelectedAdapter)
                    && !_scannerPage.ViewModel.IsScanning && !_scannerPage.ViewModel.IsMonitoring)
                {
                    _scannerPage.Shutdown();
                    ToolPageHost.Children.Remove(_scannerPage);
                    _scannerPage = null;
                }
                if (_scannerPage == null)
                {
                    var view = new IpScannerView { AddDeviceDraft = ShowDeviceDraft, OpenProfileDraft = OpenScannerDraft };
                    view.Initialize(main?.SelectedAdapter, () => main == null || main.IsLoading ? null : main.SelectedAdapter, _dialogService);
                    _scannerPage = AddToolPage(view, null);
                }
                return _scannerPage;
            case ToolPageKind.Mdns:
                if (_mdnsPage == null)
                {
                    var vm = _createMdnsPageModel();
                    TrackMdns(vm);
                    _mdnsPage = AddToolPage(new MdnsDiscoveryView { DataContext = vm, AddDeviceDraft = ShowDeviceDraft }, vm.RefreshAsync);
                }
                return _mdnsPage;
            default:
                if (_testsPage == null)
                {
                    if (main == null) throw new InvalidOperationException("Network tests need the main view model.");
                    var vm = main.Diagnostics.CreatePeer();
                    if (string.IsNullOrWhiteSpace(vm.Target)) vm.Target = main.SelectedAdapter?.PingTarget.Trim() ?? "";
                    NetworkTestsView.Prepare(vm);
                    ObserveDiagnostics(vm);
                    _testsPage = AddToolPage(new NetworkTestsView { DataContext = vm }, vm.RefreshAsync);
                }
                return _testsPage;
        }
    }

    // The first read runs when the page is first shown, as the window used to do on Loaded.
    private T AddToolPage<T>(T page, Func<Task>? firstRead) where T : FrameworkElement
    {
        if (firstRead != null)
        {
            RoutedEventHandler? loaded = null;
            loaded = async (_, _) => { page.Loaded -= loaded; await firstRead(); };
            page.Loaded += loaded;
        }
        ToolPageHost.Children.Add(page);
        return page;
    }

    // ADR-085 "Test connection" in the adapter header: the Network tests page with this adapter selected.
    // A new page reads adapters when it loads; an existing idle page reads them again so the facts are current.
    // A running test keeps its selection; the page is only shown. Nothing is sent until Run test.
    private void TestConnection_Click(object sender, RoutedEventArgs e) => _ = OpenTestsForSelectedAdapterAsync();

    internal async Task OpenTestsForSelectedAdapterAsync()
    {
        if (DataContext is not MainViewModel main) return;
        bool existed = _testsPage != null;
        ShowToolPage(ToolPageKind.Tests);
        if (_testsPage?.DataContext is not AdapterDiagnosticsViewModel tests
            || !Guid.TryParse(main.SelectedAdapter?.Info.Id, out var id) || id == Guid.Empty
            || !tests.RequestAdapter(id)) return;
        if (existed && tests.CanSelect) await tests.RefreshAsync();
    }

    // "Open in separate window": another independent copy, as the rail opened before (scanner and tests only).
    private void ToolPopOut_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm) return;
        if (_toolPage == ToolPageKind.Scanner)
            new IpScannerWindow(vm.SelectedAdapter, () => vm.IsLoading ? null : vm.SelectedAdapter)
                { Owner = this, AddDeviceDraft = ShowDeviceDraft, OpenProfileDraft = OpenScannerDraft }.Show();
        else if (_toolPage == ToolPageKind.Tests && _testsPage?.DataContext is AdapterDiagnosticsViewModel tests)
            ShowNetworkTestsWindow(this, tests.CreatePeer());
    }

    // A running Link-Local change is cancelled first; exit waits for the user to try again, as the window did.
    private bool ConfirmToolPagesExit()
    {
        if (_linkLocalPage?.DataContext is ProjectApplyViewModel { IsBusy: true } apply) { apply.Cancel(); return false; }
        return true;
    }

    private void ShutdownToolPages()
    {
        _scannerPage?.Shutdown();
        _mdnsPage?.Shutdown();
        (_testsPage?.DataContext as AdapterDiagnosticsViewModel)?.Dispose();
    }
}
