using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Data;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace NetworkProfileManager
{
    public partial class MainWindow : Wpf.Ui.Controls.FluentWindow
    {
        private readonly SnackbarService        _snackbarService = new();
        private readonly ContentDialogService   _dialogService   = new();
        private ProjectWindow? _projectWindow;
        public static readonly DependencyProperty ProjectProperty =
            DependencyProperty.Register(nameof(Project), typeof(ProjectViewModel), typeof(MainWindow));
        /// <summary>The active project tab. Bindings follow it when the user switches tabs.</summary>
        public ProjectViewModel Project
        {
            get => (ProjectViewModel)GetValue(ProjectProperty);
            private set => SetValue(ProjectProperty, value);
        }
        /// <summary>All open project tabs (UI-PROJECT-TABS-01 / ADR-079).</summary>
        public ProjectTabsViewModel ProjectTabs { get; }
        private readonly Action<ProjectProfile, ProjectDevice?, Guid>? _applyRequest;

        // Device Apply & Open keeps the detailed project window (ADR-081). The apply keeps the
        // project it was started from, even if the user switches tabs; that tab cannot be closed
        // until the apply finishes.
        private void ShowProjectApply(ProjectViewModel source, ProjectProfile profile, ProjectDevice? device)
        {
            if (DataContext is not MainViewModel vm || vm.SelectedAdapter == null
                || !Guid.TryParse(vm.SelectedAdapter.Info.Id, out var target) || target == Guid.Empty)
            {
                ConfirmationDialog.Inform(this, Loc.Get("Apply.Title"), Loc.Get("Confirm.CannotStart"), Loc.Get("Workspace.TargetMissing")); return;
            }
            source.IsApplying = true;
            try
            {
                if (_applyRequest != null) { _applyRequest(profile, device, target); return; }
                var window = ProjectApplyWindow.Create(profile, device, source.ProjectName, targetAdapterId: target);
                window.Owner = this; window.ShowDialog();
                vm.Refresh();
            }
            catch { ConfirmationDialog.Inform(this, Loc.Get("Apply.Title"), Loc.Get("Confirm.CannotStart"), Loc.Get("Apply.Unsupported")); }
            finally { source.IsApplying = false; }
        }

        private void Recovery_Click(object sender, RoutedEventArgs e)
        {
            var window = ProjectApplyWindow.Create(null, null); window.Owner = this; window.ShowDialog();
        }
        private void ProjectOpened_Click(object sender, RoutedEventArgs e)
        {
            ShowToolPage(ToolPageKind.None);
            WorkspaceTabs.SelectedIndex = 0;
        }
        // Shared profile toolbar (ADR-078): "Add → In the project" opens the project profile editor.
        internal void AddProjectProfile()
        {
            ShowToolPage(ToolPageKind.None);
            WorkspaceTabs.SelectedIndex = 0;
            ProjectProfiles.AddProfile();
        }
        private void ToolExpanded(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, e.OriginalSource) && sender is FrameworkElement control) control.BringIntoView();
        }

        private async void PasteCidr_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not MainViewModel { SelectedAdapter: { EditIsStatic: true } adapter } vm) return;
            if (ClipboardHelper.ReadText() is not { } text || !Ipv4Entry.TryReadCidr(text, out var ip, out var mask))
            {
                NotificationService.Warning(Loc.Get("Uxs.CidrInvalid"));
                return;
            }
            var original = (adapter.EditIp, adapter.EditSubnet);
            if (!await ConfirmDraftAsync(Loc.Get("Uxs.PasteCidr"), Loc.Format("Uxs.CidrReview", adapter.Name, ip, mask), Loc.Get("Uxs.FillCidr"))) return;
            if (!ReferenceEquals(vm.SelectedAdapter, adapter) || vm.IsLoading || !adapter.EditIsStatic
                || original != (adapter.EditIp, adapter.EditSubnet))
            { NotificationService.Warning(Loc.Get("Uxs.CidrChanged")); return; }
            adapter.EditIp = ip;
            adapter.EditSubnet = mask;
            NotificationService.Info(Loc.Format("Uxs.CidrFilled", ip, mask));
        }

        private void SaveDraft_Click(object sender, RoutedEventArgs e)
        {
            if (DataContext is not MainViewModel { SelectedAdapter: { } target }) return;
            // ADR-081: a profile saved from the manual settings goes to the active project.
            ProjectProfiles.AddProfile(ProjectProfileConversion.ToEditor(target.CaptureDraft()));
        }

        public bool ConfirmApplicationExit()
        {
            if (DataContext is MainViewModel vm && !vm.ConfirmApplicationExit()) return false;
            if (OwnedWindows.OfType<ProjectApplyWindow>().Any(w => !w.ConfirmApplicationExit())) return false;
            if (!ConfirmToolPagesExit()) return false;
            if (OwnedWindows.OfType<ProjectDeviceDialog>().Any(w => !w.ConfirmApplicationExit())) return false;
            if (OwnedWindows.OfType<Window>().Where(w => w is IpScannerWindow or MdnsDiscoveryWindow)
                .SelectMany(w => w.OwnedWindows.OfType<ProjectDeviceDialog>()).Any(w => !w.ConfirmApplicationExit())) return false;
            // ADR-079: exit keeps every tab (including unsaved changes) for the next start.
            return ProjectTabs.PrepareExit();
        }

        private void OpenProjectClick(object sender, RoutedEventArgs e)
        {
            // Manage project always shows the active tab; a window left on another tab is replaced.
            if (_projectWindow != null && !ReferenceEquals(_projectWindow.DataContext, Project))
            {
                _projectWindow.Close();
                if (_projectWindow != null) { _projectWindow.Activate(); return; }
            }
            if (_projectWindow == null)
            {
                _projectWindow = new ProjectWindow(Project) { Owner = this };
                _projectWindow.Closed += (_, _) => _projectWindow = null;
                _projectWindow.Show();
            }
            else _projectWindow.Activate();
        }

        private void ProjectMore_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement button || button.ContextMenu == null) return;
            button.ContextMenu.DataContext = Project;
            RecentProjectsMenu.Items.Clear();
            foreach (string path in Project.RecentProjects)
            {
                var item = new System.Windows.Controls.MenuItem { Header = path.Replace("_", "__"), ToolTip = path };
                item.Click += (_, _) =>
                {
                    if (ProjectTabs.OpenPath(path)) ProjectOpened_Click(this, new RoutedEventArgs());
                };
                RecentProjectsMenu.Items.Add(item);
            }
            RecentProjectsMenu.IsEnabled = RecentProjectsMenu.Items.Count > 0;
            ReopenClosedMenu.IsEnabled = ProjectTabs.HasClosedTabs;
            DraftsFolderMenu.IsEnabled = ProjectTabs.PersistsSession;
            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            button.ContextMenu.IsOpen = true;
        }

        public MainWindow() : this(new MainViewModel(), null, layoutStore: new WindowLayoutStore()) { }

        // Component harness supplies fake NIC enumeration and isolated project IO.
        internal MainWindow(MainViewModel main, ProjectViewModel? project, Action<ProjectProfile, ProjectDevice?, Guid>? applyRequest = null,
            WindowLayoutStore? layoutStore = null, Func<ProjectApplyViewModel>? linkLocalPageModel = null,
            Func<MdnsDiscoveryViewModel>? mdnsPageModel = null)
        {
            _applyRequest = applyRequest;
            _createLinkLocalPageModel = linkLocalPageModel ?? (() => ProjectApplyView.CreateViewModel(() => this, null, null, linkLocalTool: true));
            _createMdnsPageModel = mdnsPageModel ?? (() => MdnsDiscoveryView.CreateViewModel(() => this));
            var first = project ?? new ProjectViewModel(new ProjectDialogs(this));
            // Production remembers tabs between runs; component harnesses never touch the session folder.
            ProjectTabs = new ProjectTabsViewModel(first.CreateSibling, first.Dialogs,
                project == null ? ProjectSessionStore.ForApplication() : null, first,
                keepDraftPasswords: () => ProjectSessionStore.KeepDraftPasswords);
            Project = first;
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            DataContext = main;
            Closed += (_, _) => main.Diagnostics.Dispose();
            IsVisibleChanged += (_, _) =>
            {
                if (!IsVisible && main.Diagnostics.CanStop) main.Diagnostics.StopCommand.Execute(null);
            };
            ProjectProfiles.ApplyRequested += async (id, again) =>
            {
                if (DataContext is MainViewModel vm) await vm.ApplyProjectProfileAsync(Project, id, forceReapply: again);
            };
            InitializeProjectTabs();
            RegisterProfileHotkeys();
            InitializeNavigation();
            InitializeLayout(layoutStore);
            InitializeToolActivity(main.Diagnostics);
            InitializeToolPages();

            // Fix maximized window overlapping the taskbar
            StateChanged += (s, e) =>
            {
                if (WindowState == WindowState.Maximized)
                {
                    var screen = WindowScreenPlacement.CurrentMonitor(this);
                    var area = WindowScreenPlacement.WorkArea(screen);
                    var dpi = WindowScreenPlacement.WindowDpi(this);
                    var scale = dpi > 0 ? dpi / 96 : 1;
                    MaxWidth = area.Width / scale;
                    MaxHeight = area.Height / scale;
                }
                else
                {
                    MaxWidth  = double.PositiveInfinity;
                    MaxHeight = double.PositiveInfinity;
                }
            };
        }

        protected override void OnContentRendered(EventArgs e)
        {
            base.OnContentRendered(e);

            // Wire up WPF-UI services
            _snackbarService.SetSnackbarPresenter(RootSnackbar);
            _dialogService.SetDialogHost(RootDialogHost);
            NotificationService.Initialize(_snackbarService);
        }

        // ── Copy current IP ──────────────────────────────────────────
        private void CopyIp_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement fe && fe.Tag is string ip)) return;
            if (string.IsNullOrEmpty(ip) || ip == "—") return;

            if (ClipboardHelper.TrySetText(ip))
            {
                if (sender is Wpf.Ui.Controls.Button { Icon: { } icon }) MotionCue.Play(icon);
                NotificationService.Info(Loc.Format("Status.Copied", ip));
            }
            else
                NotificationService.Warning(Loc.Get("Status.CopyFailed", "Panoya kopyalanamadı."));
        }

        // ── Theme settings ───────────────────────────────────────────
        private void OpenThemeClick(object sender, RoutedEventArgs e)
        {
            var win = new ThemeSettingsWindow { Owner = this };
            win.ShowDialog();
        }

        // ── Ping window ──────────────────────────────────────────────
        internal void ShowNetworkTests(Window owner, string? target = null, int? port = null)
        {
            var vm = DataContext as MainViewModel;
            if (vm == null) return;

            var diagnostics = vm.Diagnostics.CreatePeer();
            if (target != null)
            {
                diagnostics.Target = target;
                if (port is int destinationPort)
                {
                    diagnostics.SelectedTest = diagnostics.Presets.Single(p => p.Kind == DiagnosticTestKind.TcpPort);
                    diagnostics.Port = destinationPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }
            else if (string.IsNullOrWhiteSpace(diagnostics.Target))
                diagnostics.Target = vm.SelectedAdapter?.PingTarget.Trim() ?? "";
            ShowNetworkTestsWindow(owner, diagnostics);
        }

        private void ShowNetworkTestsWindow(Window owner, AdapterDiagnosticsViewModel diagnostics)
        {
            var window = new PingWindow(diagnostics) { Owner = owner };
            TrackDiagnosticWindow(window, diagnostics);
            window.Show();
        }

        private void ShowDeviceDraft(Window owner, ProjectDevice seed)
        {
            var project = Project;
            var dialog = new ProjectDeviceDialog(project, device: null, seed) { Owner = owner };
            dialog.ShowDialog();
            if (ReferenceEquals(Project, project) && project.Devices.Any(device => device.Id == seed.Id))
            {
                ShowToolPage(ToolPageKind.None);
                WorkspaceTabs.SelectedIndex = 1;
            }
        }

        // Return the profile viewport to the adapter facts on selection change.
        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!(DataContext is MainViewModel vm)) return;

            // Route destructive-action confirmations through the Fluent dialog host.
            vm.ConfirmHandler = ConfirmAsync;
            vm.ConfirmImportHandler = (detail, canAdd) => ConfirmDraftAsync(Loc.Get("Uxs.ImportTitle"), detail,
                canAdd ? Loc.Get("Uxs.ImportAdd") : "");
            vm.ApplyConfirmHandler = ConfirmApplyAsync;
            vm.ActiveProjectProvider = () => Project;
            // A project file picked through Import opens through the project's validated path.
            vm.ImportProjectHandler = path =>
            {
                ProjectTabs.OpenPath(path);
                WorkspaceTabs.SelectedIndex = 0;
            };

            vm.PropertyChanged += (s, args) =>
            {
                if (args.PropertyName == nameof(MainViewModel.SelectedAdapter))
                {
                    if (WorkspaceTabs.SelectedIndex == 0)
                    {
                        RightPanel.ScrollToTop();
                    }
                }
            };
        }

        /// <summary>
        /// Ctrl+1..5 apply the Nth profile of the active project tab to the selected adapter (ADR-081).
        /// </summary>
        private void RegisterProfileHotkeys()
        {
            for (int i = 0; i < MainViewModel.HotkeyProfileCount; i++)
            {
                int index = i;   // captured per iteration
                var command = new NetworkProfileManager.Commands.RelayCommand(
                    async _ =>
                    {
                        if (DataContext is MainViewModel vm)
                            await vm.ApplyProfileByIndexAsync(index);
                    });

                InputBindings.Add(new KeyBinding(
                    command,
                    Key.D1 + index,
                    ModifierKeys.Control));
            }
        }

        private async Task<bool> ConfirmApplyAsync(ApplyConfirmation review)
        {
            if (!IsVisible || WindowState == WindowState.Minimized) ShowFromTray();
            var result = await _dialogService.ShowAsync(ApplyConfirmationContent.CreateDialog(review), System.Threading.CancellationToken.None);
            return result == ContentDialogResult.Primary;
        }

        internal async Task ShowHistoryDetailsAsync(HistoryEntry entry)
        {
            string detail = Loc.Get("LocalApply.OldHistory") + "\n" + entry.OldIp + " → " + entry.NewIp;
            if (entry.RecoveryOperationId is Guid operation)
            {
                try
                {
                    var request = await Task.Run(() => new ProjectApplyJournal().ReadSnapshot(operation));
                    if (!Guid.TryParse(entry.AdapterId, out var adapterId) || adapterId != request.Before.Identity.Id)
                        throw new System.IO.InvalidDataException();
                    var review = new ApplyConfirmation(request);
                    detail = review.Adapter + "\n" + string.Join("\n", review.Rows.Select(row => row.Label + ": " + row.Value));
                }
                catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or ArgumentException
                    or InvalidOperationException or System.Text.Json.JsonException or ProjectValidationException)
                { detail = Loc.Get("Uxs.HistorySnapshotUnavailable"); }
            }
            if (!IsVisible || DataContext is MainViewModel { IsLoading: true } || RootDialogHost.Content != null) return;
            await _dialogService.ShowAsync(new ContentDialog
            {
                Title = Loc.Get("Uxs.HistoryDetails"),
                Content = new System.Windows.Controls.TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap },
                CloseButtonText = Loc.Get("Common.Close"), DefaultButton = ContentDialogButton.Close
            }, System.Threading.CancellationToken.None);
        }

        // ADR-085: "History (N)" in the Last change line opens the full log in the Fluent dialog host.
        private void OpenHistory_Click(object sender, RoutedEventArgs e) => _ = ShowHistoryAsync();

        internal ContentDialog? HistoryDialog { get; private set; }

        internal async Task ShowHistoryAsync()
        {
            if (DataContext is not MainViewModel { SelectedAdapter: { } adapter } vm || vm.IsLoading
                || !IsVisible || RootDialogHost.Content != null) return;
            Func<Task>? next = null;
            ContentDialog? dialog = null;
            // The host shows one dialog at a time, so an action closes this one first and runs afterwards.
            ICommand Then(Func<object?, bool> canRun, Func<object?, Task> run) => new Commands.RelayCommand(parameter =>
            {
                if (dialog == null || next != null || !canRun(parameter)) return;
                next = () => run(parameter); dialog.Hide(ContentDialogResult.None);
            }, canRun);
            var model = new HistoryDialogModel(adapter,
                Then(vm.RevertCommand.CanExecute, parameter => { vm.RevertCommand.Execute(parameter); return Task.CompletedTask; }),
                Then(parameter => parameter is HistoryEntry, parameter => ShowHistoryDetailsAsync((HistoryEntry)parameter!)),
                Then(vm.ClearHistoryCommand.CanExecute, _ => { vm.ClearHistoryCommand.Execute(null); return Task.CompletedTask; }));
            dialog = new ContentDialog
            {
                Title = Loc.Format("History.DialogTitle", adapter.Name),
                Content = new HistoryPanel { DataContext = model },
                DialogMaxWidth = 720,
                SecondaryButtonText = Loc.Get("History.RecoveryButton"),
                CloseButtonText = Loc.Get("Common.Close"),
                DefaultButton = ContentDialogButton.Close
            };
            HistoryDialog = dialog;
            ContentDialogResult result;
            try { result = await _dialogService.ShowAsync(dialog, System.Threading.CancellationToken.None); }
            finally { HistoryDialog = null; }
            if (result == ContentDialogResult.Secondary) { Recovery_Click(this, new RoutedEventArgs()); return; }
            if (next == null) return;
            // Let the host release the closed dialog before the action opens its own confirmation.
            for (int i = 0; i < 50 && RootDialogHost.Content != null; i++)
                await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Background);
            await next();
        }

        private async Task<bool> ConfirmAsync(string title, string message)
        {
            var dialog = new ContentDialog
            {
                Title             = title,
                Content           = message,
                PrimaryButtonText = Loc.Get("Common.Yes", "Evet"),
                CloseButtonText   = Loc.Get("Common.Cancel", "İptal")
            };
            var result = await _dialogService.ShowAsync(dialog, System.Threading.CancellationToken.None);
            return result == ContentDialogResult.Primary;
        }

        private async Task<bool> ConfirmDraftAsync(string title, string message, string action)
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = new System.Windows.Controls.ScrollViewer
                {
                    MaxHeight = 240, VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
                    Content = new System.Windows.Controls.TextBlock { Text = message, TextWrapping = TextWrapping.Wrap }
                },
                PrimaryButtonText = action, CloseButtonText = Loc.Get("Common.Cancel"), DefaultButton = ContentDialogButton.Close
            };
            dialog.Loaded += (_, _) => dialog.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input,
                new Action(() => dialog.MoveFocus(new TraversalRequest(FocusNavigationDirection.Last))));
            return await _dialogService.ShowAsync(dialog, System.Threading.CancellationToken.None) == ContentDialogResult.Primary;
        }

        private void ProjectFeedbackUpdated(object sender, DataTransferEventArgs e)
        {
            // Save moved into the "…" menu (owner request); the cue plays on that visible button.
            if (Project?.FileFeedback == Loc.Get("Ux.Saved") && ProjectMore?.Icon is { } icon)
                MotionCue.Play(icon);
        }
    }
}
