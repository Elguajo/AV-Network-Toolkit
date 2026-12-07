using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

internal static partial class Program
{
    private static void RenderAdapterVisibility(string output)
    {
        AppPaths.OverrideDataDirectory(Path.Combine(output, "adapter-fixture"));
        try
        {
            foreach (var theme in new[] { "Dark", "Light" })
            foreach (var minimum in new[] { false, true })
            {
                ApplyRenderTheme(theme);
                int reads = 0;
                var main = new MainViewModel(() =>
                {
                    reads++;
                    return new() {
                        new() { Id = "ethernet", Name = "Ethernet", AdapterType = "Ethernet", IsConnected = true, CurrentIp = "192.0.2.10" },
                        new() { Id = "usb", Name = "USB Ethernet (disconnected)", AdapterType = "Ethernet" },
                        new() { Id = "wifi", Name = "Wi-Fi", AdapterType = "Wireless80211" },
                        new() { Id = "vpn", Name = "Radmin VPN", AdapterType = "Ethernet" },
                        new() { Id = "hyperv", Name = "vEthernet (lab)", AdapterType = "Ethernet" },
                        new() { Id = "filter", Name = "Ethernet-WFP Native MAC Layer LightWeight Filter-0000", IsSystemInterface = true },
                        new() { Id = "wan", Name = "WAN miniport", IsSystemInterface = true }
                    };
                });
                var project = new ProjectViewModel(new FakeDialogs(), new FakeBrowser());
                var window = new MainWindow(main, project) { Width = minimum ? 760 : 1200, Height = minimum ? 520 : 900 };
                window.Show(); Pump();
                // ADR-087: the adapter list lives in the page-header picker; Show all is a check box inside it.
                var picker = (ToggleButton)window.FindName("AdapterPicker");
                var popup = (Popup)window.FindName("AdapterPickerPopup");
                var panel = (AdapterListPanel)window.FindName("AdapterPickerList");
                var heading = (TextBlock)window.FindName("AdapterHeading");
                var testConnection = (FrameworkElement)window.FindName("TestConnection");
                if (!picker.IsVisible || popup.IsOpen || heading.Text != "Ethernet" || AutomationProperties.GetName(picker) != "Ethernet"
                    || string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(picker)))
                    throw new Exception("Adapter picker is hidden, open, or unnamed at start.");
                AssertWorkspaceBounds(window, picker);
                CaptureToolbar((FrameworkElement)window.FindName("AdapterHeader"), window, Path.Combine(output, $"adapter-header-{theme}-{minimum}.png"));
                void OpenPicker()
                {
                    picker.IsChecked = true; Pump(); Pump();
                    if (!popup.IsOpen) throw new Exception("Adapter picker did not open.");
                }
                OpenPicker();
                var list = Descendants(panel).OfType<ListBox>().Single();
                var showAll = (CheckBox)panel.FindName("ShowAllAdapters");
                if (list.Items.Count != 5 || showAll.IsChecked != false || main.SelectedAdapter?.Info.Id != "ethernet")
                    throw new Exception("Default list hid a working adapter or showed plumbing.");
                if (AutomationProperties.GetName(showAll) != Loc.Get("Adapters.ShowAll")) throw new Exception("Missing Show all accessible name.");
                if (!list.IsKeyboardFocusWithin) throw new Exception("Opening the picker did not move focus to the adapter list.");
                showAll.Focus(); Pump();
                if (!showAll.IsKeyboardFocusWithin) throw new Exception("Show all cannot receive keyboard focus.");
                var selected = main.SelectedAdapter;
                selected.EditIp = "192.0.2.42";
                CapturePopup(panel, Path.Combine(output, $"adapter-picker-{theme}-{minimum}.png"));
                ((IToggleProvider)new CheckBoxAutomationPeer(showAll).GetPattern(PatternInterface.Toggle)).Toggle(); Pump();
                if (list.Items.Count != 7 || !main.ShowAllAdapters || !ReferenceEquals(main.SelectedAdapter, selected) || !popup.IsOpen
                    || selected.EditIp != "192.0.2.42" || reads != 1) throw new Exception("Show all closed the picker, reloaded, dropped drafts or changed target.");
                CapturePopup(panel, Path.Combine(output, $"adapter-picker-all-{theme}-{minimum}.png"));

                // Enter on an adapter chooses it and closes the picker; choosing changes no settings.
                list.SelectedItem = main.Adapters.Single(a => a.Info.Id == "wifi"); Pump();
                list.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(list)!, 0, Key.Enter) { RoutedEvent = Keyboard.KeyDownEvent }); Pump();
                if (popup.IsOpen || picker.IsChecked == true || main.SelectedAdapter?.Info.Id != "wifi" || heading.Text != "Wi-Fi")
                    throw new Exception("Enter did not choose the adapter and close the picker.");
                // Escape closes without changing the choice.
                OpenPicker();
                list.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(list)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent }); Pump();
                if (popup.IsOpen || main.SelectedAdapter?.Info.Id != "wifi") throw new Exception("Escape did not close the picker, or changed the adapter.");

                // Hiding the selected filter clears the target; the picker stays visible and says so.
                OpenPicker();
                list.SelectedItem = main.Adapters.Single(a => a.Info.Id == "filter"); Pump();
                ((IToggleProvider)new CheckBoxAutomationPeer(showAll).GetPattern(PatternInterface.Toggle)).Toggle(); Pump();
                if (main.SelectedAdapter != null || list.SelectedItem != null || list.Items.Count != 5 || reads != 1)
                    throw new Exception("Hiding a selected filter silently switched targets.");
                picker.IsChecked = false; Pump();
                if (!picker.IsVisible || heading.Text != Loc.Get("Adapters.PickerNone") || testConnection.IsVisible)
                    throw new Exception("Without an adapter the picker is hidden, unlabeled, or Test connection stays.");
                Capture(window, Path.Combine(output, $"adapters-cleared-{theme}-{minimum}.png"));
                window.Close(); main.Diagnostics.Dispose(); Pump();
            }
        }
        finally { AppPaths.OverrideDataDirectory(null); }
    }

    private static void CapturePopup(FrameworkElement content, string path)
    {
        // Let a popup's opening layout settle before capturing its own visual root.
        var settle = System.Diagnostics.Stopwatch.StartNew();
        while (settle.ElapsedMilliseconds < 200) { Pump(); System.Threading.Thread.Sleep(10); }
        var root = (FrameworkElement)PresentationSource.FromVisual(content).RootVisual;
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth), (int)Math.Ceiling(root.ActualHeight), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(root);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        png.Save(stream);
    }
}
