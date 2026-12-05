using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views;

public partial class MdnsDiscoveryView : UserControl
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private Action? _close;
    private MdnsDiscoveryViewModel ViewModel => (MdnsDiscoveryViewModel)DataContext;
    internal Action<Window, ProjectDevice>? AddDeviceDraft { get; set; }

    // Constructor never enumerates or opens a socket; the host sets the view model.
    public MdnsDiscoveryView()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => (DataContext as MdnsDiscoveryViewModel)?.Poll();
        Loaded += (_, _) => _timer.Start();
    }

    // Production composition shared by the tool page and the window. Opening is read-only.
    internal static MdnsDiscoveryViewModel CreateViewModel(Func<Window?> owner)
    {
        var interfaces = new WindowsMdnsInterfaces();
        var export = new CsvDialog { Owner = owner };
        return new(interfaces, new MdnsDiscoverySession(interfaces, new WindowsMdnsReceiverFactory()), export);
    }

    /// <summary>Shows the footer Close button only when the view is hosted in its own window.</summary>
    internal Action? CloseAction
    {
        set { _close = value; CloseButton.Visibility = value == null ? Visibility.Collapsed : Visibility.Visible; }
    }

    /// <summary>Stops polling and releases the listener. Called once by the host when it closes.</summary>
    internal void Shutdown()
    {
        _timer.Stop();
        (DataContext as MdnsDiscoveryViewModel)?.Dispose();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => _close?.Invoke();
    private void ClearFilter_Click(object sender, RoutedEventArgs e) => ViewModel.Filter = "";
    private void CopyAddress_Click(object sender, RoutedEventArgs e)
    {
        var vm = ViewModel;
        vm.Poll();
        if (vm.SelectedIpv4(vm.SelectedService) is not { } address)
        { TransferFeedback.Text = Loc.Get("Uxs.MdnsSelectAddress"); return; }
        TransferFeedback.Text = ClipboardHelper.TrySetText(address) ? Loc.Format("Status.Copied", address) : Loc.Get("Status.CopyFailed");
    }
    private void AddDevice_Click(object sender, RoutedEventArgs e)
    {
        var vm = ViewModel;
        vm.Poll();
        if (vm.SelectedIpv4(vm.SelectedService) is not { } address
            || vm.SelectedService is not MdnsDisplayRow row || AddDeviceDraft == null || Window.GetWindow(this) is not { } owner)
        { TransferFeedback.Text = Loc.Get("Uxs.MdnsSelectAddress"); return; }
        var service = row.Service;
        AddDeviceDraft(owner, new ProjectDevice
        {
            Ip = address, Name = address, Type = service.ServiceType,
            Notes = Loc.Format("Uxs.MdnsDraftNotes", service.Hostname, service.Port)
        });
    }
    private sealed class CsvDialog : IMdnsExport
    {
        public Func<Window?> Owner = () => null;
        public bool Save(string csv)
        {
            var dialog = new SaveFileDialog { Title = Loc.Get("Mdns.ExportWarning"), Filter = Loc.Get("Mdns.CsvFilter"),
                DefaultExt = ".csv", AddExtension = true, FileName = "mdns.csv", OverwritePrompt = true };
            if (dialog.ShowDialog(Owner()) != true) return false;
            File.WriteAllText(dialog.FileName, csv, new UTF8Encoding(true)); return true;
        }
    }
}
