using System;
using System.Windows;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views;

public partial class MdnsDiscoveryWindow : Wpf.Ui.Controls.FluentWindow
{
    private readonly MdnsDiscoveryViewModel _viewModel;
    internal Action<Window, ProjectDevice>? AddDeviceDraft { get => View.AddDeviceDraft; set => View.AddDeviceDraft = value; }
    // Tests provide all boundaries. Constructor never enumerates or opens a socket.
    public MdnsDiscoveryWindow(MdnsDiscoveryViewModel viewModel)
    {
        InitializeComponent(); DataContext = _viewModel = viewModel;
        View.CloseAction = Close;
        Closed += (_, _) => View.Shutdown();
    }
    internal static MdnsDiscoveryWindow Create()
    {
        MdnsDiscoveryWindow? window = null;
        window = new MdnsDiscoveryWindow(MdnsDiscoveryView.CreateViewModel(() => window));
        // Opening the window is read-only. Refresh lists NICs; Start stays deliberate.
        window.Loaded += async (_, _) => await window._viewModel.RefreshAsync();
        return window;
    }
}
