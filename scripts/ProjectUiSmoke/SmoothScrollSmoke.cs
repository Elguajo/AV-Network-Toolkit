using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;

internal static partial class Program
{
    // UI-SMOOTH-SCROLL-01: the wheel glides on the real workspace page, adapter list and grouped
    // device list (WPF-UI templates), instead of jumping a whole step on the first frame.
    private static void CheckSmoothScroll(string output)
    {
        AppPaths.OverrideDataDirectory(Path.Combine(output, "smooth-scroll-fixture"));
        SmoothWheelScrolling.Register();
        var previous = SmoothWheelScrolling.IsEnabled;
        SmoothWheelScrolling.IsEnabled = () => true;   // the host may have Windows animations off
        try
        {
            var adapters = Enumerable.Range(1, 40).Select(i => new AdapterInfo
            {
                Id = $"{i:00000000}-1111-4111-8111-111111111111", Name = $"Ethernet {i}", AdapterType = "Ethernet",
                CurrentIp = $"192.0.2.{i}", CurrentSubnet = "255.255.255.0", IsConnected = true
            }).ToList();
            var main = new MainViewModel(() => adapters.Select(a => a).ToList());
            var project = new ProjectViewModel(new FakeDialogs(), new FakeBrowser()) { ProjectName = "Scroll" };
            for (int i = 1; i <= 12; i++)
                if (!project.TryStoreProfile(new ProjectProfileEditor { Name = $"Profile {i}", Mode = "static", Address = $"198.51.100.{i}", DnsMode = "static", Dns1 = "198.51.100.53" }))
                    throw new Exception(project.Error);
            for (int i = 1; i <= 40; i++)
            {
                project.NewDeviceCommand.Execute(null);
                project.DeviceEditor.Name = $"Device {i}";
                project.DeviceEditor.WebUrl = $"https://192.0.2.{i}/";
                project.DeviceEditor.ProfileId = project.Profiles[i % 3].Id;
                project.KeepDeviceCommand.Execute(null);
            }
            if (project.Devices.Count != 40) throw new Exception($"Device fixture kept {project.Devices.Count} of 40.");
            var window = new MainWindow(main, project, (_, _, _) => { }) { Width = 760, Height = 520 };
            window.Show(); Pump();
            try
            {
                var page = (ScrollViewer)window.FindName("RightPanel");
                Glides("workspace page", page, page.Content as UIElement ?? page);

                // ADR-087: the adapter list is in the page-header picker flyout.
                var picker = (System.Windows.Controls.Primitives.ToggleButton)window.FindName("AdapterPicker");
                picker.IsChecked = true; Pump(); Pump();
                var pickerPanel = (FrameworkElement)window.FindName("AdapterPickerList");
                var adapterList = (ListBox)Descendants(pickerPanel).OfType<ListBox>().Single(l => l.Name == "AdapterList");
                Glides("adapter list", Viewer(adapterList), Item(adapterList));
                picker.IsChecked = false; Pump();

                var sections = (TabControl)window.FindName("WorkspaceTabs");
                sections.SelectedIndex = 1; Pump();
                var deviceList = Descendants(window).OfType<ListBox>().Single(l => l.IsVisible && l.ItemsSource == project.DeviceView);
                if (!deviceList.IsGrouping) throw new Exception("Device list fixture is not grouped.");
                Glides("grouped device list", Viewer(deviceList), Item(deviceList));
            }
            finally { window.Close(); Pump(); }
        }
        finally { SmoothWheelScrolling.IsEnabled = previous; }
    }

    private static void Glides(string name, ScrollViewer viewer, UIElement source)
    {
        if (viewer.ScrollableHeight < 100) throw new Exception($"{name}: fixture does not scroll ({viewer.ScrollableHeight}).");
        viewer.ScrollToTop(); Pump();
        double notch = SmoothWheelScrolling.DistancePerNotch(SystemParameters.WheelScrollLines, viewer.ViewportHeight);
        double expected = Math.Min(2 * notch, viewer.ScrollableHeight);
        var samples = new List<double>();
        EventHandler sample = (_, _) => samples.Add(viewer.VerticalOffset);
        CompositionTarget.Rendering += sample;
        try
        {
            for (int i = 0; i < 2; i++)
                source.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, -120) { RoutedEvent = UIElement.MouseWheelEvent });
            if (!SmoothWheelScrolling.IsGliding(viewer)) throw new Exception($"{name}: the wheel did not start a glide.");
            var end = DateTime.UtcNow.AddMilliseconds(600);
            while (DateTime.UtcNow < end && SmoothWheelScrolling.IsGliding(viewer))
            {
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
                Thread.Sleep(4);
            }
            Pump();
        }
        finally { CompositionTarget.Rendering -= sample; }
        var between = samples.Where(s => s > 0.5 && s < expected - 0.5).Distinct().Count();
        if (SmoothWheelScrolling.IsGliding(viewer) || Math.Abs(viewer.VerticalOffset - expected) > 0.5 || between < 3)
            throw new Exception($"{name}: offset {viewer.VerticalOffset} of {expected}, {between} intermediate frames, gliding {SmoothWheelScrolling.IsGliding(viewer)}.");
        Console.WriteLine($"{name}: {expected} units over {between} intermediate frames.");
    }

    private static ScrollViewer Viewer(ListBox list) => Descendants(list).OfType<ScrollViewer>().First();

    private static UIElement Item(ListBox list) => (UIElement)list.ItemContainerGenerator.ContainerFromIndex(0)
        ?? Descendants(list).OfType<ListBoxItem>().First();
}
