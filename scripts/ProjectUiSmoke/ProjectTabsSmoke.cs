using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

// UI-PROJECT-TABS-01 / ADR-079: open project documents; ADR-087: listed vertically in the Projects sidebar.
// Isolated: fake adapters, fake dialogs, no session folder, no network or file dialogs.
internal static partial class Program
{
    private static void RenderProjectTabs(string output, string theme, int width, int height)
    {
        var isolatedRoot = Path.Combine(output, "project-tabs-fixture-" + theme + width);
        AppPaths.OverrideDataDirectory(isolatedRoot);
        try
        {
            var id = Guid.Parse("11111111-1111-4111-8111-111111111111");
            // ADR-081: row Apply takes the short path; a fixture stands in for the network.
            var fixture = new ApplyFixture();
            fixture.Snapshot = fixture.Snapshot with { Identity = fixture.Snapshot.Identity with { Id = id } };
            var service = new LocalProfileApplyService(fixture, fixture,
                _ => Task.FromResult<IReadOnlyList<ApplyAdapterIdentity>>(new[] { fixture.Snapshot.Identity }), _ => throw new Exception(), 1);
            var main = new MainViewModel(() => new()
            {
                new() { Id = id.ToString(), Name = "Ethernet", Description = "Realtek PCIe GbE Family Controller", AdapterType = "Ethernet",
                    CurrentIp = "192.0.2.100", CurrentSubnet = "255.255.255.0", IsConnected = true }
            }, apply: service);
            var dialogs = new FakeDialogs(); var browser = new FakeBrowser();
            var hall = new ProjectViewModel(dialogs, browser) { ProjectName = "Demo Hall" };
            if (!hall.TryStoreProfile(new ProjectProfileEditor { Name = "Video wall", Mode = "static", Address = "192.0.2.100" })) throw new Exception(hall.Error);
            ProjectViewModel? applySource = null; var applying = false;
            MainWindow? window = null;
            window = new MainWindow(main, hall, (_, _, _) => throw new Exception("Row Apply opened the detailed device window."))
            { Width = width, Height = height };
            window.Show(); Pump();
            var closedDuringApply = false;
            main.ApplyConfirmHandler = _ =>
            {
                applySource = window!.Project; applying = window.Project.IsApplying;
                closedDuringApply = window.ProjectTabs.Close(window.Project);
                return Task.FromResult(false);
            };
            var tabs = window.ProjectTabs;
            var strip = (TabControl)window.FindName("ProjectTabStrip");
            var bar = (FrameworkElement)window.FindName("ProjectBar");
            var newProject = (Wpf.Ui.Controls.Button)window.FindName("NewProject");
            var sidebar = (FrameworkElement)window.FindName("ProjectSidebar");
            var sidebarScroll = (ScrollViewer)window.FindName("ProjectSidebarScroll");
            var count = (TextBlock)window.FindName("OpenProjectsCount");
            var title = (TextBlock)window.FindName("ProjectTitle");
            var panel = Descendants(window).OfType<ProjectProfilesPanel>().Single();
            if (tabs.PersistsSession || tabs.Tabs.Count != 1 || !ReferenceEquals(strip.SelectedItem, hall) || AutomationProperties.GetName(strip) != Loc.Get("Tabs.Strip"))
                throw new Exception("Project tab strip did not start with the injected project.");
            // ADR-087: the open projects are in the sidebar; the page header names the active one; no tab joins the page.
            if (!IsInside(strip, sidebar) || !IsInside(newProject, sidebar)) throw new Exception("Open projects or New project are not in the Projects sidebar.");
            if (bar.ActualHeight > 52) throw new Exception($"Project header grew beyond one row: {bar.ActualHeight}.");
            if (title.Text != hall.ProjectName || count.Text != Loc.Format("Projects.OpenCount", 1, ProjectTabsViewModel.MaxTabs))
                throw new Exception($"Project header or open count is wrong: '{title.Text}', '{count.Text}'.");
            var page = (Border)window.FindName("ProjectPage");
            if (page.CornerRadius != new CornerRadius(8)) throw new Exception("Project page kept a tab-join corner.");
            var firstTab = (TabItem)strip.ItemContainerGenerator.ContainerFromItem(hall);
            var summary = Descendants(firstTab).OfType<TextBlock>().Single(t => t.Name == "TabSummary");
            if (summary.Text != Loc.Format("Projects.Summary", Loc.Get("Projects.Profiles1"), Loc.Format("Projects.DevicesN", 0)))
                throw new Exception("Open project summary line is wrong: " + summary.Text);
            var notice = (FrameworkElement)window.FindName("SessionNotice");
            if (notice.IsVisible) throw new Exception("Session notice shown without a message.");
            if (window.Title != Loc.Format("Tabs.TitleFormat", hall.ProjectName, Loc.Get("App.Title")))
                throw new Exception("Window title does not name the active project: " + window.Title);

            // New tab: right of the active one, workspace follows it, nothing else changes.
            newProject.Command.Execute(null); Pump();
            var second = window.Project;
            if (tabs.Tabs.Count != 2 || ReferenceEquals(second, hall) || !ReferenceEquals(strip.SelectedItem, second)
                || !ReferenceEquals(panel.DataContext, second) || hall.Profiles.Count != 1 || second.Profiles.Count != 0)
                throw new Exception("New project tab did not become the active workspace project.");
            if (title.Text != second.ProjectName || secondTabBelow(strip, hall, second) is false)
                throw new Exception("New project is not shown in the header or not listed below the active one.");
            second.ProjectName = "Hotel — Main Auditorium and Lobby Extended Name";
            Pump();
            var secondItem = (TabItem)strip.ItemContainerGenerator.ContainerFromItem(second);
            var hallItem = (TabItem)strip.ItemContainerGenerator.ContainerFromItem(hall);
            var header = Descendants(secondItem).OfType<TextBlock>().First(t => t.Text == second.ProjectName);
            var itemRight = secondItem.TranslatePoint(new Point(secondItem.ActualWidth, 0), sidebar).X;
            if (header.ActualWidth >= secondItem.ActualWidth || itemRight > sidebar.ActualWidth + 0.5 || Math.Abs(secondItem.ActualWidth - hallItem.ActualWidth) > 0.5)
                throw new Exception("Long project name was not trimmed inside its row, or rows differ in width.");
            if (AutomationProperties.GetName(secondItem) != Loc.Format("Tabs.UnsavedName", second.ProjectName))
                throw new Exception("Unsaved state is not in the tab's accessible name.");
            AssertUnsavedMarker(secondItem, unsaved: true);
            AssertUnsavedMarker(hallItem, unsaved: true);
            hall.TryStoreProfile(new ProjectProfileEditor { Name = "Control", Mode = "dhcp" });

            // Switching back keeps each project's own state.
            tabs.Active = hall; Pump();
            if (!ReferenceEquals(window.Project, hall) || !ReferenceEquals(panel.DataContext, hall) || hall.Profiles.Count != 2 || second.Profiles.Count != 0)
                throw new Exception("Switching tabs mixed project state.");
            Capture(window, Path.Combine(output, $"project-tabs-{theme}-{width}.png"));
            CaptureToolbar(sidebar, window, Path.Combine(output, $"project-tabs-sidebar-{theme}-{width}.png"));

            // Ctrl+Tab cycles project tabs even with focus inside the workspace sections.
            var sections = (TabControl)window.FindName("WorkspaceTabs");
            var sectionIndex = sections.SelectedIndex;
            Keyboard.Focus(Descendants(panel).OfType<Control>().First(c => c.Focusable && c.IsVisible)); Pump();
            PressKey(window, Key.Tab, ModifierKeys.Control);
            if (!ReferenceEquals(tabs.Active, second) || sections.SelectedIndex != sectionIndex)
                throw new Exception("Ctrl+Tab did not switch project tabs, or it switched workspace sections.");
            tabs.Active = hall; Pump();

            // Apply keeps its source project and blocks closing that tab.
            var apply = Descendants(panel).OfType<Wpf.Ui.Controls.Button>().First(b => b.Tag is ProjectProfile p && p.Name == "Control" && b.IsVisible
                && b.ContextMenu == null);
            apply.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            AwaitUi(() => applySource != null && !main.IsLoading, "Row Apply did not reach the review.");
            if (!ReferenceEquals(applySource, hall) || !applying || closedDuringApply || hall.IsApplying || !tabs.Tabs.Contains(hall) || fixture.Executed != 0)
                throw new Exception("Apply lost its source project or the running-apply close guard.");

            // Tab context menu offers the documented actions.
            var menu = hallItem.ContextMenu ?? throw new Exception("Project tab has no context menu.");
            menu.PlacementTarget = hallItem; menu.IsOpen = true; Pump();
            var headers = menu.Items.OfType<MenuItem>().Select(m => m.Header?.ToString()).ToArray();
            foreach (var key in new[] { "Workspace.SaveProject", "Project.SaveAs", "Tabs.Close", "Tabs.CloseOthers", "Tabs.CloseRight", "Tabs.CopyPath", "Tabs.ShowInFolder" })
                if (!headers.Contains(Loc.Get(key))) throw new Exception("Tab menu is missing " + key);
            if (menu.Items.OfType<MenuItem>().Single(m => m.Header?.ToString() == Loc.Get("Tabs.CopyPath")).IsEnabled)
                throw new Exception("Copy file path is enabled for a project that was never saved.");
            menu.IsOpen = false; Pump();

            // Up to ten projects, then New is disabled; a short window scrolls the list instead of clipping it.
            while (tabs.CanAddTab)
            {
                newProject.Command.Execute(null); window.Project.ProjectName = "Site " + tabs.Tabs.Count;
                Pump();
            }
            Pump(); Pump();
            bool overflow = sidebarScroll.ExtentHeight > sidebarScroll.ViewportHeight + 0.5;
            if (tabs.Tabs.Count != ProjectTabsViewModel.MaxTabs || newProject.IsEnabled || width < 1000 && !overflow
                || count.Text != Loc.Format("Projects.OpenCount", ProjectTabsViewModel.MaxTabs, ProjectTabsViewModel.MaxTabs))
                throw new Exception($"Project limit or list scrolling mismatch: tabs={tabs.Tabs.Count}, newEnabled={newProject.IsEnabled}, extent={sidebarScroll.ExtentHeight}, viewport={sidebarScroll.ViewportHeight}, count={count.Text}.");
            if (bar.ActualHeight > 52) throw new Exception("Project header wrapped onto a second row.");
            AssertWorkspaceBounds(window, newProject);
            AssertWorkspaceBounds(window, (FrameworkElement)window.FindName("ProjectMore"));
            AssertWorkspaceBounds(window, (FrameworkElement)window.FindName("OpenProjectFile"));
            // The active project is scrolled into view; every row has the sidebar's width.
            var activeItem = (TabItem)strip.ItemContainerGenerator.ContainerFromItem(tabs.Active);
            var activeTop = activeItem.TranslatePoint(new Point(), sidebarScroll).Y;
            if (activeTop < -0.5 || activeTop + activeItem.ActualHeight > sidebarScroll.ViewportHeight + 0.5)
                throw new Exception($"Active project is outside the visible list: top {activeTop}, viewport {sidebarScroll.ViewportHeight}.");
            var widths = tabs.Tabs.Select(t => Math.Round(((TabItem)strip.ItemContainerGenerator.ContainerFromItem(t)).ActualWidth)).Distinct().ToArray();
            if (widths.Length != 1) throw new Exception("Project rows differ in width: " + string.Join(", ", widths));
            // "×" appears on hover or focus only; unsaved rows keep the dot.
            foreach (var t in tabs.Tabs)
            {
                var item = (TabItem)strip.ItemContainerGenerator.ContainerFromItem(t);
                var close = Descendants(item).OfType<Wpf.Ui.Controls.Button>().Single(b => b.Name == "CloseTab");
                var dot = Descendants(item).OfType<System.Windows.Shapes.Ellipse>().Single(e => e.Name == "UnsavedDot");
                bool hovered = item.IsMouseOver || item.IsKeyboardFocused;
                if (!hovered && close.IsVisible) throw new Exception("A project row shows × without hover or focus.");
                if (!hovered && t.HasUnsavedChanges && !dot.IsVisible) throw new Exception("An unsaved project row lost its dot.");
            }
            Capture(window, Path.Combine(output, $"project-tabs-overflow-{theme}-{width}.png"));
            CaptureToolbar(sidebar, window, Path.Combine(output, $"project-tabs-overflow-sidebar-{theme}-{width}.png"));

            // Reorder by keyboard, then close everything right of the first tab without saving.
            tabs.Active = tabs.Tabs[0]; Pump();
            PressKey(window, Key.PageDown, ModifierKeys.Control | ModifierKeys.Shift);
            if (!ReferenceEquals(tabs.Tabs[1], hall)) throw new Exception("Ctrl+Shift+PageDown did not move the active tab.");
            dialogs.Discard = true;
            if (!tabs.CloseOthers(hall) || tabs.Tabs.Count != 1 || !ReferenceEquals(window.Project, hall) || !newProject.IsEnabled)
                throw new Exception("Close other projects did not leave only the kept tab.");
            PressKey(window, Key.W, ModifierKeys.Control);
            if (tabs.Tabs.Count != 1 || ReferenceEquals(window.Project, hall) || !window.Project.IsPristine)
                throw new Exception("Ctrl+W on the last tab did not leave one empty project.");
            if (window.Title != Loc.Get("App.Title")) throw new Exception("An empty project still names itself in the window title.");

            // Project files dropped from Explorer open in tabs (same validated open; never applies settings).
            var dropped = Path.Combine(isolatedRoot, "dropped.avnet.json");
            new ProjectStore().Save(new NetworkProject { Project = new ProjectIdentity { Id = "drop", Name = "Dropped site" } }, dropped);
            var data = new DataObject(DataFormats.FileDrop, new[] { dropped, Path.Combine(isolatedRoot, "notes.txt") });
            if (MainWindow.DroppedProjectFiles(data).Count != 1) throw new Exception("Drop accepted a non-project file.");
            window.OpenProjectFiles(MainWindow.DroppedProjectFiles(data)); Pump();
            if (tabs.Tabs.Count != 1 || tabs.Active.SavedPath != dropped || window.Title != Loc.Format("Tabs.TitleFormat", "Dropped site", Loc.Get("App.Title")))
                throw new Exception("Dropped project did not open in the empty tab.");

            // Rename in place: F2 on the tab, type, Enter.
            var droppedItem = (TabItem)strip.ItemContainerGenerator.ContainerFromItem(tabs.Active);
            droppedItem.Focus(); Pump();
            droppedItem.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(droppedItem)!, 0, Key.F2) { RoutedEvent = Keyboard.KeyDownEvent });
            Pump(); Pump();
            var box = Descendants(droppedItem).OfType<TextBox>().Single(b => b.Name == "RenameBox");
            if (!tabs.Active.IsRenaming || !box.IsVisible || !box.IsKeyboardFocused || box.Text != "Dropped site")
                throw new Exception("F2 did not open the inline rename box with the current name.");
            CaptureToolbar(sidebar, window, Path.Combine(output, $"project-tabs-rename-{theme}-{width}.png"));
            box.Text = "  Renamed hall ";
            box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box)!, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent });
            Pump();
            if (tabs.Active.IsRenaming || tabs.Active.ProjectName != "Renamed hall" || !tabs.Active.HasUnsavedChanges || box.IsVisible)
                throw new Exception("Enter did not keep the trimmed name.");

            // Don't save, then Ctrl+Shift+T with the file open again: changes come back as an unsaved copy, in the notice bar.
            dialogs.Discard = true;
            PressKey(window, Key.W, ModifierKeys.Control);
            window.OpenProjectFiles(new[] { dropped }); Pump();
            PressKey(window, Key.T, ModifierKeys.Control | ModifierKeys.Shift);
            if (tabs.Tabs.Count != 2 || tabs.Active.ProjectName != "Renamed hall" || tabs.Active.SavedPath != null || !notice.IsVisible
                || tabs.SessionNotice != Loc.Format("Tabs.ReopenedAsCopy", "Renamed hall", dropped))
                throw new Exception("Reopen after Don't save did not restore the changes as a copy with a notice.");
            AssertWorkspaceBounds(window, (FrameworkElement)window.FindName("DismissSessionNotice"));
            Capture(window, Path.Combine(output, $"project-tabs-notice-{theme}-{width}.png"));
            ((Wpf.Ui.Controls.Button)window.FindName("DismissSessionNotice")).Command.Execute(null); Pump();
            if (notice.IsVisible) throw new Exception("Dismiss did not hide the session notice.");

            // ADR-087 Recent: recent files that are not open; a click opens through the regular open; a missing file stays listed.
            var other = Path.Combine(isolatedRoot, "other-site.avnet.json");
            new ProjectStore().Save(new NetworkProject { Project = new ProjectIdentity { Id = "other", Name = "Other site" } }, other);
            var missing = Path.Combine(isolatedRoot, "gone", "missing.avnet.json");
            dialogs.Recent.AddRange(new[] { dropped, other, missing });
            window.RefreshRecentProjects(); Pump();
            var recentGroup = (FrameworkElement)window.FindName("RecentProjectsGroup");
            var recentRows = Descendants((DependencyObject)window.FindName("RecentProjectsList")).OfType<Button>().ToList();
            if (!recentGroup.IsVisible || window.RecentProjectItems.Count != 2 || recentRows.Count != 2
                || window.RecentProjectItems.Any(r => r.Path == dropped) || window.RecentProjectItems[1].Exists
                || window.RecentProjectItems[1].Caption != Loc.Format("Projects.RecentMissing", RecentProjectItem.ShortFolder(Path.GetDirectoryName(missing)!)))
                throw new Exception("Recent group does not list exactly the closed files, with the missing one marked.");
            if (AutomationProperties.GetName(recentRows[0]) != Loc.Format("Projects.RecentOpen", "other-site"))
                throw new Exception("Recent row has no accessible name.");
            AssertWorkspaceBounds(window, recentRows[1]);
            Capture(window, Path.Combine(output, $"project-tabs-recent-{theme}-{width}.png"));
            var before = tabs.Tabs.Count;
            recentRows[0].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            if (tabs.Tabs.Count != before + 1 || tabs.Active.SavedPath != other || window.RecentProjectItems.Any(r => r.Path == other))
                throw new Exception("Opening a recent project did not add it to Open and remove it from Recent.");
            if (main.SelectedAdapter?.Name != "Ethernet" || fixture.Executed != 0) throw new Exception("Opening a recent project changed the adapter or applied settings.");
            window.Close(); Pump();
        }
        finally { AppPaths.OverrideDataDirectory(null); }
    }

    private static void AssertUnsavedMarker(TabItem item, bool unsaved)
    {
        var dot = Descendants(item).OfType<System.Windows.Shapes.Ellipse>().Single(e => e.Name == "UnsavedDot");
        var close = Descendants(item).OfType<Wpf.Ui.Controls.Button>().Single(b => b.Name == "CloseTab");
        bool hovered = item.IsMouseOver || item.IsKeyboardFocused;
        if (unsaved && !hovered && (dot.Visibility != Visibility.Visible || close.Visibility == Visibility.Visible))
            throw new Exception("Unsaved tab does not show the dot in place of ×.");
        if (!unsaved && (dot.Visibility == Visibility.Visible || (close.Visibility == Visibility.Visible) != hovered))
            throw new Exception("Saved project row shows × without hover or focus, or hides it on hover.");
    }

    private static bool IsInside(DependencyObject element, DependencyObject container)
    {
        for (var node = element; node != null; node = VisualTreeHelper.GetParent(node)) if (ReferenceEquals(node, container)) return true;
        return false;
    }

    private static bool secondTabBelow(TabControl strip, object first, object second)
    {
        var a = (FrameworkElement)strip.ItemContainerGenerator.ContainerFromItem(first);
        var b = (FrameworkElement)strip.ItemContainerGenerator.ContainerFromItem(second);
        return b.TranslatePoint(new Point(), a).Y >= a.ActualHeight - 0.5;
    }

    private static void PressKey(MainWindow window, Key key, ModifierKeys modifiers)
    {
        // Same window key bindings and window-level preview handler as a real key press
        // (synthetic events cannot carry modifier state).
        foreach (var binding in window.InputBindings.OfType<KeyBinding>())
            if (binding.Key == key && binding.Modifiers == modifiers) { binding.Command.Execute(binding.CommandParameter); Pump(); return; }
        if (!window.HandleProjectTabKey(key, modifiers)) throw new Exception($"No project tab shortcut for {modifiers}+{key}.");
        Pump();
    }
}
