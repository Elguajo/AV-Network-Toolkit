using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

// UI-PROJECT-TABS-01 / ADR-079: browser-style project tabs in the project bar.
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
            var main = new MainViewModel(() => new()
            {
                new() { Id = id.ToString(), Name = "Ethernet", Description = "Realtek PCIe GbE Family Controller", AdapterType = "Ethernet",
                    CurrentIp = "192.0.2.100", CurrentSubnet = "255.255.255.0", IsConnected = true }
            });
            main.SelectedAdapter!.Profiles.Add(new(new() { Name = "Office / DHCP", IsDhcp = true }));
            var dialogs = new FakeDialogs(); var browser = new FakeBrowser();
            var hall = new ProjectViewModel(dialogs, browser) { ProjectName = "Demo Hall" };
            if (!hall.TryStoreProfile(new ProjectProfileEditor { Name = "Video wall", Mode = "static", Address = "192.0.2.100" })) throw new Exception(hall.Error);
            ProjectViewModel? applySource = null; var applying = false;
            MainWindow? window = null;
            window = new MainWindow(main, hall, (_, _, _) =>
            {
                applySource = window!.Project; applying = window.Project.IsApplying;
                if (window.ProjectTabs.Close(window.Project)) throw new Exception("A tab closed while its apply was running.");
            })
            { Width = width, Height = height };
            window.Show(); Pump();
            var tabs = window.ProjectTabs;
            var strip = (TabControl)window.FindName("ProjectTabStrip");
            var bar = (FrameworkElement)window.FindName("ProjectBar");
            var newProject = (Wpf.Ui.Controls.Button)window.FindName("NewProject");
            var list = (FrameworkElement)window.FindName("ProjectTabList");
            var panel = Descendants(window).OfType<ProjectProfilesPanel>().Single();
            if (tabs.PersistsSession || tabs.Tabs.Count != 1 || !ReferenceEquals(strip.SelectedItem, hall) || AutomationProperties.GetName(strip) != Loc.Get("Tabs.Strip"))
                throw new Exception("Project tab strip did not start with the injected project.");
            if (bar.ActualHeight > 52) throw new Exception($"Project bar with tabs grew beyond one row: {bar.ActualHeight}.");
            if (list.IsVisible) throw new Exception("All-tabs list shown without overflow.");

            // New tab: right of the active one, workspace follows it, nothing else changes.
            newProject.Command.Execute(null); Pump();
            var second = window.Project;
            if (tabs.Tabs.Count != 2 || ReferenceEquals(second, hall) || !ReferenceEquals(strip.SelectedItem, second)
                || !ReferenceEquals(panel.DataContext, second) || main.SelectedAdapter!.Profiles.Count != 1)
                throw new Exception("New project tab did not become the active workspace project.");
            second.ProjectName = "Hotel — Main Auditorium and Lobby Extended Name";
            Pump();
            var secondItem = (TabItem)strip.ItemContainerGenerator.ContainerFromItem(second);
            var hallItem = (TabItem)strip.ItemContainerGenerator.ContainerFromItem(hall);
            var header = Descendants(secondItem).OfType<TextBlock>().First(t => t.Text == second.ProjectName);
            if (secondItem.ActualWidth > MainWindow.ProjectTabMaxWidth + 0.5 || header.ActualWidth >= secondItem.ActualWidth)
                throw new Exception("Long project name was not trimmed inside its tab.");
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
            CaptureToolbar(bar, window, Path.Combine(output, $"project-tabs-bar-{theme}-{width}.png"));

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
            apply.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
            if (!ReferenceEquals(applySource, hall) || !applying || hall.IsApplying || !tabs.Tabs.Contains(hall))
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

            // Overflow: up to ten projects, then New is disabled and the all-tabs list appears.
            while (tabs.CanAddTab)
            {
                newProject.Command.Execute(null); window.Project.ProjectName = "Site " + tabs.Tabs.Count;
                Pump();
            }
            Pump(); Pump();
            var scroller = Descendants(strip).OfType<ScrollViewer>().First();
            bool overflow = scroller.ExtentWidth > scroller.ViewportWidth + 0.5;
            if (width >= 1000 && overflow) throw new Exception("Ten tabs did not fit by shrinking at normal width.");
            if (!window.ProjectTabsCompact) throw new Exception("Narrow tabs kept the folder icon.");
            if (tabs.Tabs.Count != ProjectTabsViewModel.MaxTabs || newProject.IsEnabled || list.IsVisible != overflow || width < 1000 && !overflow)
            {
                var host = (FrameworkElement)window.FindName("ProjectTabHost");
                throw new Exception($"Tab limit/overflow mismatch: tabs={tabs.Tabs.Count}, newEnabled={newProject.IsEnabled}, list={list.IsVisible}, strip={strip.ActualWidth}/{strip.MaxWidth}, host={host.ActualWidth}, extent={scroller.ExtentWidth}, viewport={scroller.ViewportWidth}.");
            }
            if (bar.ActualHeight > 52) throw new Exception("Overflowing tabs wrapped onto a second row.");
            AssertWorkspaceBounds(window, newProject);
            AssertWorkspaceBounds(window, (FrameworkElement)window.FindName("ProjectMore"));
            // Browser-like sizing: all tabs share one width, never below the minimum.
            var widths = tabs.Tabs.Select(t => ((TabItem)strip.ItemContainerGenerator.ContainerFromItem(t)).ActualWidth).Distinct().ToArray();
            if (widths.Length != 1 || widths[0] < MainWindow.ProjectTabMinWidth - 0.5)
                throw new Exception("Tabs did not shrink evenly: " + string.Join(", ", widths));
            if (!overflow && newProject.TranslatePoint(new Point(), strip).X - strip.ActualWidth > 8)
                throw new Exception("\"+\" is not next to the last tab.");
            Capture(window, Path.Combine(output, $"project-tabs-overflow-{theme}-{width}.png"));
            CaptureToolbar(bar, window, Path.Combine(output, $"project-tabs-overflow-bar-{theme}-{width}.png"));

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
        if (!unsaved && (dot.Visibility == Visibility.Visible || close.Visibility != Visibility.Visible))
            throw new Exception("Saved tab does not show ×.");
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
