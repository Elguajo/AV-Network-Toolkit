using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

internal static partial class Program
{
    private static void RenderWorkspace(string output, string theme, int width, int height)
    {
        var isolatedRoot = Path.Combine(output, "workspace-fixture-" + theme + width);
        AppPaths.OverrideDataDirectory(isolatedRoot);
        try
        {
            var id = Guid.Parse("11111111-1111-4111-8111-111111111111");
            // ADR-081: row Apply, Apply again and the tray use the short apply path; a fixture stands in for the network.
            var fixture = new ApplyFixture();
            var targets = new List<Guid>(); var reviews = 0;
            var service = new LocalProfileApplyService(fixture, fixture,
                _ => Task.FromResult<IReadOnlyList<ApplyAdapterIdentity>>(new[] { fixture.Snapshot.Identity }), _ => throw new Exception(), 1,
                resolve: (adapter, _) =>
                {
                    targets.Add(adapter);
                    fixture.Snapshot = fixture.Snapshot with { Identity = fixture.Snapshot.Identity with { Id = adapter } };
                    return Task.FromResult(fixture.Snapshot.Identity);
                });
            var main = new MainViewModel(() => new()
            {
                new() { Id = id.ToString(), Name = "Ethernet", Description = "Realtek PCIe GbE Family Controller", AdapterType = "Ethernet",
                    CurrentIp = "192.0.2.100", CurrentSubnet = "255.255.255.0", CurrentPrimaryDns = "198.51.100.53", IsConnected = true },
                new() { Id = "22222222-2222-4222-8222-222222222222", Name = "USB Ethernet", AdapterType = "Ethernet", IsConnected = false },
                new() { Id = "33333333-3333-4333-8333-333333333333", Name = "Wi-Fi", AdapterType = "Wireless80211", IsDhcp = true,
                    CurrentIp = "198.51.100.25", CurrentSubnet = "255.255.255.0", IsConnected = true }
            }, apply: service);
            var dialogs = new FakeDialogs(); var browser = new FakeBrowser();
            var project = new ProjectViewModel(dialogs, browser) { ProjectName = "Demo Hall" };
            foreach (var (name, address) in new[] { ("Woxcon Video Wall", "192.0.2.100"), ("Extron Control", "198.51.100.100"), ("DSP / Dante", "203.0.113.100") })
            {
                var draft = new ProjectProfileEditor { Name = name, Mode = "static", Address = address, DnsMode = "static", Dns1 = "198.51.100.53" };
                if (!project.TryStoreProfile(draft)) throw new Exception(project.Error);
            }
            if (!project.TryStoreProfile(new() { Name = "Office / DHCP" })) throw new Exception(project.Error);
            project.DeviceEditor.Name = "TouchPanel — Main";
            project.DeviceEditor.WebUrl = "https://192.0.2.20:8443/web/panel/index.html#!/main";
            project.DeviceEditor.ProfileId = project.Profiles[0].Id;
            project.KeepDeviceCommand.Execute(null);
            var requested = 0; Guid? target = null; ProjectDevice? requestedDevice = null;
            var window = new MainWindow(main, project, (_, device, adapter) => { requested++; target = adapter; requestedDevice = device; })
            { Width = width, Height = height };
            window.Show(); Pump();
            // The window installs its own review dialog; the fixture records and declines every review instead.
            main.ApplyConfirmHandler = _ => { reviews++; return Task.FromResult(false); };
            main.ConfirmHandler = (_, _) => { reviews++; return Task.FromResult(false); };
            var localPanel = Descendants(window).OfType<ProfilePanel>().Single();
            var projectSource = Descendants(window).OfType<ProjectProfilesPanel>().Single();
            // ADR-081: one list. The heading/toolbar sits above the project's profiles; no second store, no source selector.
            var profileLists = Descendants(window).OfType<ItemsControl>().Where(c => c.ItemsSource is System.Collections.IEnumerable source
                && source.GetType().GetGenericArguments().Any(t => t == typeof(ProjectProfile)) && projectSource.IsAncestorOf(c)).ToList();
            if (window.FindName("ProfileScopes") != null || Descendants(window).OfType<ComboBox>().Any(c => localPanel.IsAncestorOf(c) || projectSource.IsAncestorOf(c))
                || !localPanel.IsVisible || !projectSource.IsVisible || profileLists.Count != 1 || !ReferenceEquals(profileLists[0].ItemsSource, project.Profiles)
                || Descendants(window).OfType<TextBlock>().Any(t => t.IsVisible && (t.Text == "On this computer" || t.Text == "Project profiles"))
                || localPanel.TranslatePoint(new Point(), window).Y >= projectSource.TranslatePoint(new Point(), window).Y)
                throw new Exception("Profiles are not one list under one heading.");
            var shortcuts = Descendants(projectSource).OfType<TextBlock>().Where(t => t.Name == "Shortcut").Select(t => t.Text).ToArray();
            if (!shortcuts.SequenceEqual(new[] { "Ctrl+1", "Ctrl+2", "Ctrl+3", "Ctrl+4" }))
                throw new Exception("Project rows lost their Ctrl+N labels: " + string.Join(",", shortcuts));
            var projectBar = (FrameworkElement)window.FindName("ProjectBar");
            if (projectBar.ActualHeight > 52) throw new Exception("Project header expanded beyond one row.");
            // ADR-087: New project and Open… are in the Projects sidebar; the project header has Save and "…".
            var newProject = (Wpf.Ui.Controls.Button)window.FindName("NewProject");
            var barMore = (Wpf.Ui.Controls.Button)window.FindName("ProjectMore");
            var saveButton = (Wpf.Ui.Controls.Button)window.FindName("SaveProjectButton");
            var openFile = (Wpf.Ui.Controls.Button)window.FindName("OpenProjectFile");
            var sidebarPanel = (FrameworkElement)window.FindName("ProjectSidebar");
            if (!ReferenceEquals(newProject.Command, project.NewCommand) || !newProject.IsVisible || !newProject.IsEnabled
                || AutomationProperties.GetName(newProject) != Loc.Get("Project.New") || !sidebarPanel.IsAncestorOf(newProject))
                throw new Exception("Visible New project action lost its existing command, accessible name or sidebar place.");
            if (!ReferenceEquals(saveButton.Command, project.SaveCommand) || !projectBar.IsAncestorOf(saveButton) || !projectBar.IsAncestorOf(barMore)
                || !ReferenceEquals(openFile.Command, project.OpenCommand) || !sidebarPanel.IsAncestorOf(openFile))
                throw new Exception("Save/… are not in the project header, or Open… is not in the sidebar.");
            foreach (var action in new FrameworkElement[] { newProject, barMore, saveButton, openFile }) AssertWorkspaceBounds(window, action);
            var openItem = (MenuItem)window.FindName("OpenProject");
            var saveItem = (MenuItem)window.FindName("SaveProject");
            if (openItem.InputGestureText != "Ctrl+O" || saveItem.InputGestureText != "Ctrl+S"
                || !window.InputBindings.OfType<System.Windows.Input.KeyBinding>().Any(k => k.Key == System.Windows.Input.Key.O && k.Modifiers == System.Windows.Input.ModifierKeys.Control)
                || !window.InputBindings.OfType<System.Windows.Input.KeyBinding>().Any(k => k.Key == System.Windows.Input.Key.S && k.Modifiers == System.Windows.Input.ModifierKeys.Control))
                throw new Exception("Open/Save lost their menu entries or shortcuts.");
            newProject.Focus(); Pump();
            if (!newProject.IsKeyboardFocusWithin) throw new Exception("New project cannot receive keyboard focus.");
            barMore.Focus(); Pump();
            if (!barMore.IsKeyboardFocusWithin) throw new Exception("Project menu cannot receive keyboard focus.");
            CaptureToolbar(projectBar, window, Path.Combine(output, $"project-bar-{theme}-{width}.png"));
            Capture(window, Path.Combine(output, $"workspace-adapter-{theme}-{width}.png"));
            var selectedLocal = Descendants(projectSource).OfType<Wpf.Ui.Controls.Button>().Single(b => b.Content?.ToString() == Loc.Get("Profiles.Selected"));
            if (selectedLocal.IsEnabled) throw new Exception("Selected is an executable Apply action.");
            var selectedCard = Descendants(projectSource).OfType<Border>().Single(b => b.Tag is true);
            selectedCard.BringIntoView(); Pump();
            CaptureToolbar(selectedCard, window, Path.Combine(output, $"current-row-{theme}-{width}.png"));
            var initialInfo = main.SelectedAdapter!.Info;
            main.SelectedAdapter.UpdateInfo(new() { Id = initialInfo.Id, Name = initialInfo.Name, CurrentIp = initialInfo.CurrentIp,
                CurrentSubnet = initialInfo.CurrentSubnet, CurrentGateway = "192.0.2.1", IsConnected = true }); Pump();
            if (Descendants(projectSource).OfType<Wpf.Ui.Controls.Button>().Any(b => b.Content?.ToString() == Loc.Get("Profiles.Selected")))
                throw new Exception("Observed mismatch retained Selected.");
            main.SelectedAdapter.UpdateInfo(initialInfo); Pump();
            if (!Descendants(projectSource).OfType<Wpf.Ui.Controls.Button>().Any(b => b.Content?.ToString() == Loc.Get("Profiles.Selected")))
                throw new Exception("Observed restoration did not refresh Selected.");
            var actions = (FrameworkElement)localPanel.FindName("ProfileActions");
            actions.BringIntoView(); Pump(); AssertWorkspaceBounds(window, actions);
            var import = Descendants(actions).OfType<Wpf.Ui.Controls.Button>().Single(b => ReferenceEquals(b.Command, main.ImportProfilesCommand));
            var originalLink = ((System.Windows.Media.SolidColorBrush)import.Foreground).Color;
            ProfileToolbarAppearance.Apply(theme == "Dark" ? Wpf.Ui.Appearance.ApplicationTheme.Light : Wpf.Ui.Appearance.ApplicationTheme.Dark); Pump();
            if (((System.Windows.Media.SolidColorBrush)import.Foreground).Color == originalLink) throw new Exception("Toolbar did not update its link palette on the existing window.");
            ProfileToolbarAppearance.Apply(Wpf.Ui.Appearance.ApplicationTheme.HighContrast); Pump();
            if (!ReferenceEquals(import.Foreground, SystemColors.ControlTextBrush)) throw new Exception("High contrast toolbar did not use system text colors.");
            ProfileToolbarAppearance.Apply(theme == "Dark" ? Wpf.Ui.Appearance.ApplicationTheme.Dark : Wpf.Ui.Appearance.ApplicationTheme.Light); Pump();
            CaptureToolbar(actions, window, Path.Combine(output, $"toolbar-{theme}-{width}.png"));
            var divider = (Border)localPanel.FindName("ProfileActionsDivider");
            File.WriteAllText(Path.Combine(output, $"toolbar-metrics-{theme}-{width}.txt"),
                $"Actions: {actions.ActualWidth}x{actions.ActualHeight}; divider {divider.ActualWidth}x{divider.ActualHeight} at {divider.TranslatePoint(new Point(), actions)}, brush {divider.Background}");
            var addButton = (Wpf.Ui.Controls.Button)localPanel.FindName("AddButton");
            var export = (Wpf.Ui.Controls.Button)localPanel.FindName("ExportButton");
            import.Focus(); Pump();
            if (!import.IsKeyboardFocusWithin) throw new Exception("Import cannot receive keyboard focus.");
            for (var step = 0; step < 2; step++)
            {
                ((UIElement)System.Windows.Input.Keyboard.FocusedElement).MoveFocus(new(System.Windows.Input.FocusNavigationDirection.Next)); Pump();
            }
            if (!addButton.IsKeyboardFocusWithin) throw new Exception("Import → Export → Add keyboard order was lost.");
            // ADR-081: Export saves the project file (no store menu); Add opens the project profile editor directly.
            if (export.ContextMenu != null || addButton.ContextMenu != null) throw new Exception("Export/Add still ask which store.");
            var saveAsPrompts = dialogs.SavePrompts;
            export.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            if (dialogs.SavePrompts != saveAsPrompts + 1) throw new Exception("Export did not ask where to save the project file.");
            // Add opens the in-page profile editor; no profile window appears.
            addButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            var inlineEditor = (Expander)Descendants(window).OfType<ProjectProfilesPanel>().Single().FindName("ProfileEditor");
            if (!project.HasProfileDraft || !project.ProfileDraftIsNew || !inlineEditor.IsVisible || !inlineEditor.IsExpanded
                || project.ProfileDraft!.Name.Length != 0)
                throw new Exception("Add did not open an empty in-page profile editor.");
            var settle = System.Diagnostics.Stopwatch.StartNew();
            while (settle.ElapsedMilliseconds < 400) { Pump(); System.Threading.Thread.Sleep(5); }
            var nameField = (FrameworkElement)Descendants(inlineEditor).OfType<ProjectProfileFields>().Single().FindName("NameField");
            if (!nameField.IsKeyboardFocusWithin) throw new Exception("Add did not focus the new profile's name. Focused: " + System.Windows.Input.Keyboard.FocusedElement + " nameVisible=" + nameField.IsVisible + " active=" + window.IsActive);
            Capture(window, Path.Combine(output, $"toolbar-add-editor-{theme}-{width}.png"));
            AssertWorkspaceBounds(window, nameField);
            if (!project.CancelProfileDraft()) throw new Exception("Cancel did not close an untouched in-page editor.");
            Pump();
            if (inlineEditor.IsVisible) throw new Exception("Cancelled in-page editor stayed visible.");
            Capture(window, Path.Combine(output, $"toolbar-focus-{theme}-{width}.png"));
            if (project.Profiles.Count != 4) throw new Exception("Toolbar actions changed the project's profiles.");
            var selectedProject = Descendants(projectSource).OfType<Wpf.Ui.Controls.Button>().Single(b => b.Content?.ToString() == Loc.Get("Profiles.Selected"));
            if (selectedProject.IsEnabled) throw new Exception("Project Selected is an executable Apply action.");
            project.SelectedProfile = project.Profiles[1]; Pump();
            if (selectedProject.Content?.ToString() != Loc.Get("Profiles.Selected")) throw new Exception("Editing selection replaced observed state.");
            var currentMenu = Descendants(projectSource).OfType<Wpf.Ui.Controls.Button>().Single(b => b.Tag is ProjectProfile p && p.Id == project.Profiles[0].Id && b.ContextMenu != null);
            currentMenu.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            ((MenuItem)currentMenu.ContextMenu!.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); currentMenu.ContextMenu.IsOpen = false; Pump();
            AwaitUi(() => reviews == 1 && !main.IsLoading, "Current profile's explicit reapply did not reach the review.");
            if (targets.LastOrDefault() != id || requested != 0 || fixture.Executed != 0) throw new Exception("Current profile's explicit reapply was lost.");
            if (width < 1000) Descendants(window).OfType<ProjectProfilesPanel>().Single().BringIntoView();
            Pump();
            AssertReadableProfileRows(window, $"{theme}-{width}");
            Capture(window, Path.Combine(output, $"workspace-project-{theme}-{width}.png"));
            // File operations remain available through the actual overflow menu.
            projectBar.BringIntoView(); Pump();
            var more = (Wpf.Ui.Controls.Button)window.FindName("ProjectMore");
            AssertWorkspaceBounds(window, more);
            more.Focus(); more.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            var menu = more.ContextMenu!;
            if (!menu.IsOpen || !ReferenceEquals(menu.DataContext, project)
                || !ReferenceEquals(((MenuItem)menu.Items[0]).Command, project.OpenCommand)
                || !ReferenceEquals(((MenuItem)menu.Items[1]).Command, project.SaveCommand)
                || !ReferenceEquals(((MenuItem)menu.Items[2]).Command, project.SaveAsCommand)
                || !menu.Items.OfType<MenuItem>().Any(item => item.Header?.ToString() == Loc.Get("Apply.Recovery")))
                throw new Exception("Compact project menu lost its commands or project context.");
            menu.Items.OfType<MenuItem>().Single(item => item.Header?.ToString() == Loc.Get("Workspace.ManageProject"))
                .RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            var manager = window.OwnedWindows.OfType<ProjectWindow>().Single(w => w.IsVisible);
            if (!ReferenceEquals(manager.DataContext, project)) throw new Exception("Manage project opened another document.");
            manager.Close(); menu.IsOpen = false; Pump();
            // AUD-07: below 600 px the button reads "Apply"; its target stays in the tooltip and automation name.
            static string TargetOf(Wpf.Ui.Controls.Button b)
            {
                string content = b.Content?.ToString() ?? "";
                if (content != Loc.Get("Common.Apply")) return content;
                string name = AutomationProperties.GetName(b);
                if (name != b.ToolTip?.ToString()) throw new Exception("Compact Apply lost its target in the tooltip or automation name.");
                return name;
            }
            var apply = Descendants(window).OfType<Wpf.Ui.Controls.Button>().First(b => b.Tag is ProjectProfile && TargetOf(b) == "Apply to Ethernet");
            apply.BringIntoView(); Pump();
            AssertWorkspaceBounds(window, apply);
            apply.Focus(); Pump();
            if (!apply.IsKeyboardFocusWithin || !apply.MoveFocus(new(System.Windows.Input.FocusNavigationDirection.Next)))
                throw new Exception("Workspace profile actions were not keyboard reachable.");
            apply.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            AwaitUi(() => reviews == 2 && !main.IsLoading, "Profile Apply did not reach the short review.");
            if (targets.LastOrDefault() != id || requested != 0 || browser.Opened != 0 || fixture.Executed != 0)
                throw new Exception("Profile Apply did not retain its explicit target, used the detailed window or launched a browser.");
            main.SelectedAdapter = main.Adapters[1]; Pump();
            if (TargetOf(apply) != "Apply to USB Ethernet") throw new Exception("Apply label retained the old target.");
            apply.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            AwaitUi(() => reviews == 3 && !main.IsLoading, "Apply to the second adapter did not reach the review.");
            if (targets.LastOrDefault().ToString() != main.Adapters[1].Info.Id) throw new Exception("Apply target was guessed from a profile hint.");
            main.SelectedAdapter = main.Adapters[0]; Pump();
            // A long alias must wrap its target label instead of widening the window.
            var originalInfo = main.SelectedAdapter.Info;
            var longInfo = new AdapterInfo { Id = id.ToString(), Name = "USB Ethernet — Control room service connection", IsConnected = true, CurrentIp = "192.0.2.100" };
            main.SelectedAdapter.UpdateInfo(longInfo);
            // Refreshing the existing object preserves selection; labels must follow its name.
            Pump();
            if (!TargetOf(apply).Contains("Control room")) throw new Exception("Renamed NIC did not update the target label.");
            apply.BringIntoView(); Pump(); AssertWorkspaceBounds(window, apply);
            main.SelectedAdapter.UpdateInfo(originalInfo); Pump();
            var tabs = (TabControl)window.FindName("WorkspaceTabs"); tabs.SelectedIndex = 1; Pump();
            ((FrameworkElement)window.FindName("DeviceWorkspace")).BringIntoView(); Pump();
            Capture(window, Path.Combine(output, $"workspace-devices-{theme}-{width}.png"));
            project.ApplyAndOpenCommand.Execute(null);
            if (requested != 1 || requestedDevice?.Id != project.SelectedDevice?.Id || target != id)
                throw new Exception("Main device action bypassed selected target.");
            dialogs.Open = false; project.OpenDeviceCommand.Execute(null);
            if (browser.Opened != 0) throw new Exception("Declined Open launched a browser.");
            dialogs.Open = true; project.OpenDeviceCommand.Execute(null);
            if (browser.Opened != 1) throw new Exception("Explicit Open did not use the fake browser.");
            tabs.SelectedIndex = 0; Pump();
            // ADR-085: no Manual network settings section; the profile editor applies once instead.
            if (window.FindName("ManualApply") != null || window.FindName("ManualValidation") != null)
                throw new Exception("The profile page still shows Manual network settings.");
            Capture(window, Path.Combine(output, $"workspace-profiles-{theme}-{width}.png"));
            // ADR-084: in-page fields are detached. Validation failure, refused exit and Cancel retain the old record.
            var original = project.Profiles[0];
            var editor = EditProfileInPage(window, original);
            var draftEditor = project.ProfileDraft!;
            if (project.ProfileDraftIsNew || draftEditor.Id != original.Id) throw new Exception("Edit opened a new profile instead of the selected one.");
            draftEditor.Name = "Unsaved in-page edit"; Pump();
            Capture(window, Path.Combine(output, $"workspace-editor-{theme}-{width}.png"));
            var once = InlineProfileButton(window, "ApplyOnceDraft");
            once.BringIntoView(); Pump(); AssertWorkspaceBounds(window, once);
            if (once.Content?.ToString() != main.ApplyOnceLabel || !once.IsEnabled)
                throw new Exception("Apply once does not name the selected adapter.");
            draftEditor.Address = "invalid";
            var keep = InlineProfileButton(window, "KeepDraft");
            ClickInlineProfileButton(window, "KeepDraft");
            if (!ReferenceEquals(project.Profiles[0], original) || !editor.IsVisible || !ReferenceEquals(project.ProfileDraft, draftEditor)
                || string.IsNullOrEmpty(InlineProfileError(window).Text))
                throw new Exception("Invalid in-page edit replaced the retained profile.");
            keep.BringIntoView(); Pump();
            AssertWorkspaceBounds(window, keep);
            Capture(window, Path.Combine(output, $"workspace-editor-error-{theme}-{width}.png"));
            dialogs.Discard = false; var prompts = dialogs.DiscardPrompts;
            if (window.ConfirmApplicationExit() || dialogs.DiscardPrompts != prompts + 1
                || !ReferenceEquals(project.ProfileDraft, draftEditor) || draftEditor.Name != "Unsaved in-page edit")
                throw new Exception("Tray exit did not protect the detached in-page draft.");
            ClickInlineProfileButton(window, "CancelDraft");
            if (!editor.IsVisible || !ReferenceEquals(project.ProfileDraft, draftEditor)) throw new Exception("Declined Cancel discarded the in-page draft.");
            dialogs.Discard = true; ClickInlineProfileButton(window, "CancelDraft");
            if (editor.IsVisible || project.HasProfileDraft || !ReferenceEquals(project.Profiles[0], original))
                throw new Exception("Discarded in-page edit changed the retained profile.");
            dialogs.Discard = false;
            if (window.ConfirmApplicationExit()) throw new Exception("Main/tray exit lost the shared project draft.");
            var manage = new ProjectWindow(project) { Owner = window }; manage.Show(); Pump(); manage.Close(); Pump();
            if (manage.IsVisible || !ReferenceEquals(window.Project, project) || !project.HasUnsavedChanges)
                throw new Exception("Closing Manage project discarded the main workspace.");
            main.SelectedAdapter = null; Pump();
            Capture(window, Path.Combine(output, $"workspace-no-adapter-{theme}-{width}.png"));
            main.SelectedAdapter = main.Adapters[0]; Pump();
            foreach (var control in Descendants(window).OfType<Control>().Where(c => c.IsVisible))
            {
                if (control is not (System.Windows.Controls.TextBox or ComboBox or ListBox or TabControl) || control.TemplatedParent != null) continue;
                if (string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)))
                    throw new Exception("Unnamed workspace input: " + control.GetType().Name);
            }
            dialogs.Discard = true;
            if (!window.ConfirmApplicationExit()) throw new Exception("Approved workspace exit was blocked.");
            projectBar.BringIntoView(); Pump();
            var retainedProfiles = project.Profiles.ToArray();
            var retainedDevices = project.Devices.ToArray();
            var retainedName = project.ProjectName;
            var retainedRequests = requested;
            var retainedBrowserOpens = browser.Opened;
            var retainedAdapter = main.SelectedAdapter;
            var invokeNew = (System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(newProject)
                .GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke);
            // UI-PROJECT-TABS-01: New project opens a new tab; the current document is kept as it is, without a prompt.
            dialogs.Discard = false; prompts = dialogs.DiscardPrompts;
            invokeNew.Invoke(); Pump();
            var created = window.Project;
            if (dialogs.DiscardPrompts != prompts || ReferenceEquals(created, project) || window.ProjectTabs.Tabs.Count != 2
                || !ReferenceEquals(window.ProjectTabs.Tabs[0], project) || project.ProjectName != retainedName
                || !project.Profiles.SequenceEqual(retainedProfiles) || !project.Devices.SequenceEqual(retainedDevices) || !project.HasUnsavedChanges
                || created.Profiles.Count != 0 || created.Devices.Count != 0 || created.HasUnsavedChanges || !created.IsPristine
                || created.ProjectName != Loc.Get("Project.NewName") || created.FileName != Loc.Get("Project.Unsaved")
                || !ReferenceEquals(projectSource.DataContext, created)
                || !ReferenceEquals(main.SelectedAdapter, retainedAdapter)
                || requested != retainedRequests || browser.Opened != retainedBrowserOpens)
                throw new Exception($"Toolbar New project tab mismatch: tabs={window.ProjectTabs.Tabs.Count}, prompts={dialogs.DiscardPrompts - prompts}, kept={project.ProjectName}/{project.Profiles.Count}, new={created.ProjectName}/{created.Profiles.Count}/{created.HasUnsavedChanges}, adapter={ReferenceEquals(main.SelectedAdapter, retainedAdapter)}, requests={requested}/{retainedRequests}, browser={browser.Opened}.");
            dialogs.Discard = true;
            CaptureToolbar(projectBar, window, Path.Combine(output, $"project-bar-new-{theme}-{width}.png"));
            window.Close(); Pump();
        }
        finally { AppPaths.OverrideDataDirectory(null); }
    }

    // AUD-07: at every width each profile row shows at least 16 characters of its name, a summary
    // of at most two lines, and no address split across lines.
    private static void AssertReadableProfileRows(Window window, string label)
    {
        static double TextWidth(TextBlock block, string text) => new System.Windows.Media.FormattedText(text,
            System.Globalization.CultureInfo.InvariantCulture, block.FlowDirection,
            new System.Windows.Media.Typeface(block.FontFamily, block.FontStyle, block.FontWeight, block.FontStretch),
            block.FontSize, block.Foreground, 1.0).Width;
        var items = (ItemsControl)Descendants(window).OfType<ProjectProfilesPanel>().Single().FindName("ProfileItems");
        foreach (var item in items.Items)
        {
            var row = (DependencyObject)items.ItemContainerGenerator.ContainerFromItem(item);
            var texts = Descendants(row).OfType<StackPanel>().First(panel => Grid.GetColumn(panel) == 1).Children.OfType<TextBlock>().ToArray();
            var (name, summary) = (texts[0], texts[1]);
            var shown = name.Text[..Math.Min(16, name.Text.Length)];
            if (name.ActualWidth + 0.5 < TextWidth(name, shown))
                throw new Exception($"{label}: profile name '{name.Text}' has {name.ActualWidth:N0} px, less than its first {shown.Length} characters.");
            var layout = new System.Windows.Media.FormattedText(summary.Text, System.Globalization.CultureInfo.InvariantCulture, summary.FlowDirection,
                new System.Windows.Media.Typeface(summary.FontFamily, summary.FontStyle, summary.FontWeight, summary.FontStretch),
                summary.FontSize, summary.Foreground, 1.0) { MaxTextWidth = summary.ActualWidth };
            var lines = (int)Math.Round(layout.Height / (summary.FontSize * summary.FontFamily.LineSpacing));
            if (lines > 2) throw new Exception($"{label}: summary of '{name.Text}' wraps onto {lines} lines.");
            var longest = summary.Text.Split(' ').OrderByDescending(word => TextWidth(summary, word)).First();
            if (TextWidth(summary, longest) > summary.ActualWidth + 0.5)
                throw new Exception($"{label}: '{longest}' in the summary of '{name.Text}' is wider than its {summary.ActualWidth:N0} px line.");
        }
    }

    private static void AssertWorkspaceBounds(Window window, FrameworkElement element)
    {
        var point = element.TranslatePoint(new Point(0, 0), window);
        if (element.ActualWidth <= 0 || element.ActualHeight <= 0 || point.X < 0 || point.Y < 0
            || point.X + element.ActualWidth > window.ActualWidth + 1 || point.Y + element.ActualHeight > window.ActualHeight + 1)
            throw new Exception("Workspace action clipped at window size: " + element.GetType().Name);
    }

    private static void CaptureToolbar(FrameworkElement toolbar, Window window, string path)
    {
        var drawing = new System.Windows.Media.DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            var bounds = new Rect(0, 0, toolbar.ActualWidth, toolbar.ActualHeight);
            context.DrawRectangle((System.Windows.Media.Brush)window.FindResource("ApplicationBackgroundBrush"), null, bounds);
            context.DrawRectangle(new System.Windows.Media.VisualBrush(toolbar), null, bounds);
        }
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)toolbar.ActualWidth, (int)toolbar.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(drawing);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }
}
