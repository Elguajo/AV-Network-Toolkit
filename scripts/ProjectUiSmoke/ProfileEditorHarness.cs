using System.Windows;
using System.Windows.Controls;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

// ADR-084: the project profile editor lives inside the workspace page. These helpers drive it
// through the real MainWindow with a fake NIC list; nothing here touches the network.
internal static partial class Program
{
    private static MainWindow ShowProfileEditorHost(ProjectViewModel project, bool minimum)
    {
        var main = new MainViewModel(() => [new() { Id = "11111111-1111-4111-8111-111111111111", Name = "Ethernet fixture",
            CurrentIp = "192.0.2.20", CurrentSubnet = "255.255.255.0", IsConnected = true }]);
        var window = new MainWindow(main, project, (_, _, _) => throw new Exception("Unexpected apply"))
        { Width = minimum ? 760 : 1200, Height = minimum ? 520 : 850 };
        window.Show(); window.Activate(); Pump();
        return window;
    }

    private static ProjectProfilesPanel ProfilesPanel(Window window) => Descendants(window).OfType<ProjectProfilesPanel>().Single();

    private static Expander InlineProfileEditor(Window window) => (Expander)ProfilesPanel(window).FindName("ProfileEditor");

    private static Wpf.Ui.Controls.Button InlineProfileButton(Window window, string name) =>
        (Wpf.Ui.Controls.Button)ProfilesPanel(window).FindName(name);

    private static TextBlock InlineProfileError(Window window) => (TextBlock)ProfilesPanel(window).FindName("EditorError");

    // The editor expands with an animation and focuses its first field once the page is idle.
    private static void SettleProfileEditor()
    {
        var settle = System.Diagnostics.Stopwatch.StartNew();
        while (settle.ElapsedMilliseconds < 400) { Pump(); System.Threading.Thread.Sleep(5); }
    }

    /// <summary>Opens the in-page editor for an existing profile through the row's "…" → Edit menu.</summary>
    private static Expander EditProfileInPage(Window window, ProjectProfile profile)
    {
        var more = Descendants(ProfilesPanel(window)).OfType<Wpf.Ui.Controls.Button>()
            .Single(b => b.Tag is ProjectProfile p && p.Id == profile.Id && b.ContextMenu != null);
        more.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
        var edit = more.ContextMenu!.Items.OfType<MenuItem>().Single(i => i.Header?.ToString() == Loc.Get("Common.Edit"));
        edit.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); more.ContextMenu.IsOpen = false;
        SettleProfileEditor();
        var section = InlineProfileEditor(window);
        if (!section.IsVisible || !section.IsExpanded) throw new Exception("Edit did not open the in-page profile editor.");
        return section;
    }

    private static void ClickInlineProfileButton(Window window, string name)
    {
        InlineProfileButton(window, name).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        Pump();
    }
}
