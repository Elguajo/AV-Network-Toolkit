using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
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
            var main = new MainViewModel(() => new()
            {
                new() { Id = id.ToString(), Name = "Ethernet", Description = "Realtek PCIe GbE Family Controller", AdapterType = "Ethernet",
                    CurrentIp = "192.0.2.100", CurrentSubnet = "255.255.255.0", CurrentPrimaryDns = "198.51.100.53", IsConnected = true },
                new() { Id = "22222222-2222-4222-8222-222222222222", Name = "USB Ethernet", AdapterType = "Ethernet", IsConnected = false },
                new() { Id = "33333333-3333-4333-8333-333333333333", Name = "Wi-Fi", AdapterType = "Wireless80211", IsDhcp = true,
                    CurrentIp = "198.51.100.25", CurrentSubnet = "255.255.255.0", IsConnected = true }
            });
            foreach (var (name, address) in new[] { ("Woxcon Video Wall", "192.0.2.100"), ("Extron Control", "198.51.100.100"), ("DSP / Dante", "203.0.113.100") })
                main.SelectedAdapter!.Profiles.Add(new(new() { Name = name, IpAddress = address }));
            main.SelectedAdapter!.Profiles.Add(new(new() { Name = "Office / DHCP", IsDhcp = true }));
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
            var localPanel = Descendants(window).OfType<ProfilePanel>().Single();
            var projectSource = Descendants(window).OfType<ProjectProfilesPanel>().Single();
            // ADR-078: one list; both stores are visible together and there is no source selector.
            if (window.FindName("ProfileScopes") != null || Descendants(window).OfType<ComboBox>().Any(c => localPanel.IsAncestorOf(c) || projectSource.IsAncestorOf(c))
                || !localPanel.IsVisible || !projectSource.IsVisible
                || !Descendants(localPanel).OfType<ItemsControl>().Any(c => ReferenceEquals(c.ItemsSource, main.SelectedAdapter!.Profiles))
                || !Descendants(projectSource).OfType<ItemsControl>().Any(c => ReferenceEquals(c.ItemsSource, project.Profiles))
                || localPanel.TranslatePoint(new Point(), window).Y >= projectSource.TranslatePoint(new Point(), window).Y)
                throw new Exception("Unified profile list did not show this computer's profiles above the project's.");
            var projectBar = (FrameworkElement)window.FindName("ProjectBar");
            if (projectBar.ActualHeight > 52) throw new Exception("Compact project bar expanded beyond one row.");
            var newProject = (Wpf.Ui.Controls.Button)window.FindName("NewProject");
            var openProject = Descendants(projectBar).OfType<Wpf.Ui.Controls.Button>().Single(b => ReferenceEquals(b.Command, project.OpenCommand));
            var saveProject = (Wpf.Ui.Controls.Button)window.FindName("SaveProject");
            if (!ReferenceEquals(newProject.Command, project.NewCommand) || !newProject.IsVisible || !newProject.IsEnabled
                || AutomationProperties.GetName(newProject) != Loc.Get("Project.New"))
                throw new Exception("Visible New project action lost its existing command or accessible name.");
            foreach (var action in new[] { newProject, openProject, saveProject }) AssertWorkspaceBounds(window, action);
            if (((FrameworkElement)window.FindName("ProjectIdentity")).ActualWidth < 80)
                throw new Exception("Project actions squeezed the project identity out of the compact bar.");
            var newPosition = newProject.TranslatePoint(new Point(), projectBar);
            var openPosition = openProject.TranslatePoint(new Point(), projectBar);
            var savePosition = saveProject.TranslatePoint(new Point(), projectBar);
            if (newPosition.X + newProject.ActualWidth > openPosition.X + 1 || openPosition.X + openProject.ActualWidth > savePosition.X + 1
                || Math.Abs(newPosition.Y + newProject.ActualHeight / 2 - openPosition.Y - openProject.ActualHeight / 2) > 1
                || Math.Abs(openPosition.Y + openProject.ActualHeight / 2 - savePosition.Y - saveProject.ActualHeight / 2) > 1)
                throw new Exception("New/Open/Save project actions overlap or lost their single-row order.");
            newProject.Focus(); Pump();
            if (!newProject.IsKeyboardFocusWithin) throw new Exception("New project cannot receive keyboard focus.");
            newProject.MoveFocus(new(System.Windows.Input.FocusNavigationDirection.Next)); Pump();
            if (!openProject.IsKeyboardFocusWithin) throw new Exception("New project → Open project keyboard order was lost.");
            openProject.MoveFocus(new(System.Windows.Input.FocusNavigationDirection.Next)); Pump();
            if (!saveProject.IsKeyboardFocusWithin) throw new Exception("Open project → Save project keyboard order was lost.");
            CaptureToolbar(projectBar, window, Path.Combine(output, $"project-bar-{theme}-{width}.png"));
            Capture(window, Path.Combine(output, $"workspace-adapter-{theme}-{width}.png"));
            var selectedLocal = Descendants(localPanel).OfType<Wpf.Ui.Controls.Button>().Single(b => b.Content?.ToString() == Loc.Get("Profiles.Selected"));
            if (selectedLocal.IsEnabled) throw new Exception("Selected is an executable Apply action.");
            var selectedCard = Descendants(localPanel).OfType<Border>().Single(b => b.Tag is true);
            selectedCard.BringIntoView(); Pump();
            CaptureToolbar(selectedCard, window, Path.Combine(output, $"current-row-{theme}-{width}.png"));
            var initialInfo = main.SelectedAdapter!.Info;
            main.SelectedAdapter.UpdateInfo(new() { Id = initialInfo.Id, Name = initialInfo.Name, CurrentIp = initialInfo.CurrentIp,
                CurrentSubnet = initialInfo.CurrentSubnet, CurrentGateway = "192.0.2.1", IsConnected = true }); Pump();
            if (Descendants(localPanel).OfType<Wpf.Ui.Controls.Button>().Any(b => b.Content?.ToString() == Loc.Get("Profiles.Selected")))
                throw new Exception("Observed mismatch retained Selected.");
            main.SelectedAdapter.UpdateInfo(initialInfo); Pump();
            if (!Descendants(localPanel).OfType<Wpf.Ui.Controls.Button>().Any(b => b.Content?.ToString() == Loc.Get("Profiles.Selected")))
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
            // Export and Add ask which store; both menus keep the existing commands.
            export.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            var exportLocal = (MenuItem)localPanel.FindName("ExportLocalItem");
            if (!export.ContextMenu!.IsOpen || !ReferenceEquals(exportLocal.Command, main.ExportProfilesCommand) || !exportLocal.IsEnabled
                || ((MenuItem)localPanel.FindName("ExportProjectItem")).Header?.ToString() != Loc.Get("Profiles.ExportProject"))
                throw new Exception("Export menu lost the local export or the project file choice.");
            Capture(window, Path.Combine(output, $"toolbar-export-menu-{theme}-{width}.png"));
            export.ContextMenu.IsOpen = false; Pump();
            addButton.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            var addLocal = (MenuItem)localPanel.FindName("AddLocalItem");
            var addProjectItem = (MenuItem)localPanel.FindName("AddProjectItem");
            if (!addButton.ContextMenu!.IsOpen || !addLocal.IsEnabled || !addProjectItem.IsEnabled)
                throw new Exception("Add menu did not offer both destinations.");
            Capture(window, Path.Combine(output, $"toolbar-add-menu-{theme}-{width}.png"));
            Capture(window, Path.Combine(output, $"toolbar-focus-{theme}-{width}.png"));
            // ADR-073: twenty local slots. Five profiles must still allow Add.
            var limitProfiles = Enumerable.Range(0, MainViewModel.MaxProfilesPerAdapter - main.SelectedAdapter!.Profiles.Count)
                .Select(i => new ProfileViewModel(new() { Name = $"Slot fixture {i}", IpAddress = $"192.0.2.{101 + i}" })).ToList();
            main.SelectedAdapter.Profiles.Add(limitProfiles[0]); Pump();
            if (!addLocal.IsEnabled) throw new Exception("Styled Add still stops at five profiles.");
            foreach (var extra in limitProfiles.Skip(1)) main.SelectedAdapter.Profiles.Add(extra);
            Pump();
            if (addLocal.IsEnabled || !addProjectItem.IsEnabled || !addButton.IsEnabled)
                throw new Exception("Twenty local slots must disable only Add → On this computer.");
            CaptureToolbar(actions, window, Path.Combine(output, $"toolbar-disabled-{theme}-{width}.png"));
            foreach (var extra in limitProfiles) main.SelectedAdapter.Profiles.Remove(extra);
            Pump();
            if (!addLocal.IsEnabled) throw new Exception("Styled Add did not re-enable after removing the slot fixtures.");
            addButton.ContextMenu.IsOpen = false; Pump();
            if (project.Profiles.Count != 4 || main.SelectedAdapter!.Profiles.Count != 4)
                throw new Exception("Unified list moved profiles between stores.");
            var selectedProject = Descendants(projectSource).OfType<Wpf.Ui.Controls.Button>().Single(b => b.Content?.ToString() == Loc.Get("Profiles.Selected"));
            if (selectedProject.IsEnabled) throw new Exception("Project Selected is an executable Apply action.");
            project.SelectedProfile = project.Profiles[1]; Pump();
            if (selectedProject.Content?.ToString() != Loc.Get("Profiles.Selected")) throw new Exception("Editing selection replaced observed state.");
            var currentMenu = Descendants(projectSource).OfType<Wpf.Ui.Controls.Button>().Single(b => b.Tag is ProjectProfile p && p.Id == project.Profiles[0].Id && b.ContextMenu != null);
            currentMenu.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            ((MenuItem)currentMenu.ContextMenu!.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); currentMenu.ContextMenu.IsOpen = false; Pump();
            if (requested != 1 || target != id) throw new Exception("Current profile's explicit reapply was lost.");
            requested = 0; target = null; requestedDevice = null;
            if (width < 1000) Descendants(window).OfType<ProjectProfilesPanel>().Single().BringIntoView();
            Pump();
            Capture(window, Path.Combine(output, $"workspace-project-{theme}-{width}.png"));
            // File operations remain available through the actual overflow menu.
            projectBar.BringIntoView(); Pump();
            var more = (Wpf.Ui.Controls.Button)window.FindName("ProjectMore");
            AssertWorkspaceBounds(window, more);
            more.Focus(); more.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            var menu = more.ContextMenu!;
            if (!menu.IsOpen || !ReferenceEquals(menu.DataContext, project)
                || !ReferenceEquals(((MenuItem)menu.Items[0]).Command, project.SaveAsCommand)
                || !menu.Items.OfType<MenuItem>().Any(item => item.Header?.ToString() == Loc.Get("Apply.Recovery")))
                throw new Exception("Compact project menu lost its commands or project context.");
            ((MenuItem)menu.Items[1]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Pump();
            var manager = window.OwnedWindows.OfType<ProjectWindow>().Single(w => w.IsVisible);
            if (!ReferenceEquals(manager.DataContext, project)) throw new Exception("Manage project opened another document.");
            manager.Close(); menu.IsOpen = false; Pump();
            var apply = Descendants(window).OfType<Wpf.Ui.Controls.Button>().First(b => b.Tag is ProjectProfile && b.Content?.ToString() == "Apply to Ethernet");
            apply.BringIntoView(); Pump();
            AssertWorkspaceBounds(window, apply);
            apply.Focus(); Pump();
            if (!apply.IsKeyboardFocusWithin || !apply.MoveFocus(new(System.Windows.Input.FocusNavigationDirection.Next)))
                throw new Exception("Workspace profile actions were not keyboard reachable.");
            apply.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            if (requested != 1 || target != id || requestedDevice != null || browser.Opened != 0)
                throw new Exception("Profile Apply did not retain its explicit target or launched a browser.");
            main.SelectedAdapter = main.Adapters[1]; Pump();
            if (apply.Content?.ToString() != "Apply to USB Ethernet") throw new Exception("Apply label retained the old target.");
            apply.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            if (requested != 2 || target?.ToString() != main.Adapters[1].Info.Id) throw new Exception("Apply target was guessed from a profile hint.");
            main.SelectedAdapter = main.Adapters[0]; Pump();
            // A long alias must wrap its target label instead of widening the window.
            var originalInfo = main.SelectedAdapter.Info;
            var longInfo = new AdapterInfo { Id = id.ToString(), Name = "USB Ethernet — Control room service connection", IsConnected = true, CurrentIp = "192.0.2.100" };
            main.SelectedAdapter.UpdateInfo(longInfo);
            // Refreshing the existing object preserves selection; labels must follow its name.
            Pump();
            if (!apply.Content!.ToString()!.Contains("Control room")) throw new Exception("Renamed NIC did not update the target label.");
            apply.BringIntoView(); Pump(); AssertWorkspaceBounds(window, apply);
            main.SelectedAdapter.UpdateInfo(originalInfo); Pump();
            var tabs = (TabControl)window.FindName("WorkspaceTabs"); tabs.SelectedIndex = 1; Pump();
            ((FrameworkElement)window.FindName("DeviceWorkspace")).BringIntoView(); Pump();
            Capture(window, Path.Combine(output, $"workspace-devices-{theme}-{width}.png"));
            project.ApplyAndOpenCommand.Execute(null);
            if (requested != 3 || requestedDevice?.Id != project.SelectedDevice?.Id || target != id)
                throw new Exception("Main device action bypassed selected target.");
            dialogs.Open = false; project.OpenDeviceCommand.Execute(null);
            if (browser.Opened != 0) throw new Exception("Declined Open launched a browser.");
            dialogs.Open = true; project.OpenDeviceCommand.Execute(null);
            if (browser.Opened != 1) throw new Exception("Explicit Open did not use the fake browser.");
            tabs.SelectedIndex = 0; Pump();
            var manual = Descendants(window).OfType<Expander>().First(); manual.IsExpanded = true; Pump();
            Capture(window, Path.Combine(output, $"workspace-manual-{theme}-{width}.png"));
            // Modal fields are detached. Validation failure and Cancel retain the old record.
            var original = project.Profiles[0];
            var editor = new ProjectProfileDialog(project, original) { Owner = window, Height = height < 700 ? 480 : 700 };
            editor.Show(); Pump();
            var draftEditor = (ProjectProfileEditor)editor.DataContext; draftEditor.Name = "Unsaved modal edit";
            Capture(editor, Path.Combine(output, $"workspace-editor-{theme}-{width}.png"));
            draftEditor.Address = "invalid";
            var keep = Descendants(editor).OfType<Wpf.Ui.Controls.Button>().Single(b => b.Content?.ToString() == Loc.Get("Project.KeepProfile"));
            AssertWorkspaceBounds(editor, keep);
            keep.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            if (!ReferenceEquals(project.Profiles[0], original) || !editor.IsVisible || string.IsNullOrEmpty(((TextBlock)editor.FindName("EditorError")).Text))
                throw new Exception("Invalid modal edit replaced the retained profile.");
            Capture(editor, Path.Combine(output, $"workspace-editor-error-{theme}-{width}.png"));
            dialogs.Discard = false; var prompts = dialogs.DiscardPrompts;
            if (window.ConfirmApplicationExit() || dialogs.DiscardPrompts != prompts + 1 || editor.ConfirmApplicationExit())
                throw new Exception("Tray exit did not protect the detached modal draft.");
            editor.Close(); Pump();
            if (!editor.IsVisible) throw new Exception("Declined modal close discarded the draft.");
            dialogs.Discard = true; editor.Close(); Pump();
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
            var retainedLocalProfiles = retainedAdapter!.Profiles.ToArray();
            var invokeNew = (System.Windows.Automation.Provider.IInvokeProvider)new System.Windows.Automation.Peers.ButtonAutomationPeer(newProject)
                .GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke);
            dialogs.Discard = false; prompts = dialogs.DiscardPrompts;
            invokeNew.Invoke(); Pump();
            if (dialogs.DiscardPrompts != prompts + 1 || project.ProjectName != retainedName
                || !project.Profiles.SequenceEqual(retainedProfiles) || !project.Devices.SequenceEqual(retainedDevices))
                throw new Exception("Declined toolbar New project discarded the current document.");
            dialogs.Discard = true;
            invokeNew.Invoke(); Pump();
            if (project.Profiles.Count != 0 || project.Devices.Count != 0 || !project.HasUnsavedChanges
                || project.ProjectName != Loc.Get("Project.NewName") || project.FileName != Loc.Get("Project.Unsaved")
                || !ReferenceEquals(main.SelectedAdapter, retainedAdapter) || !retainedAdapter.Profiles.SequenceEqual(retainedLocalProfiles)
                || requested != retainedRequests || browser.Opened != retainedBrowserOpens)
                throw new Exception($"Toolbar New project mismatch: profiles={project.Profiles.Count}, devices={project.Devices.Count}, dirty={project.HasUnsavedChanges}, name={project.ProjectName}, file={project.FileName}, adapter={ReferenceEquals(main.SelectedAdapter, retainedAdapter)}, local={retainedAdapter.Profiles.SequenceEqual(retainedLocalProfiles)}, requests={requested}/{retainedRequests}, browser={browser.Opened}.");
            CaptureToolbar(projectBar, window, Path.Combine(output, $"project-bar-new-{theme}-{width}.png"));
            window.Close(); Pump();
        }
        finally { AppPaths.OverrideDataDirectory(null); }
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
