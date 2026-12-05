using System;
using System.Windows;
using System.Windows.Controls;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views;

public partial class NetworkTestsView : UserControl
{
    private Action? _close;
    public NetworkTestsView() => InitializeComponent();

    // Prepares a diagnostics peer for this view; opening only reads facts, never sends traffic.
    internal static void Prepare(AdapterDiagnosticsViewModel viewModel)
    {
        viewModel.ShowPresetCards = true;
        viewModel.ProbeCount = 4;
    }

    /// <summary>Shows the footer Close button only when the view is hosted in its own window.</summary>
    internal Action? CloseAction
    {
        set
        {
            _close = value;
            CloseButton.Visibility = value == null ? Visibility.Collapsed : Visibility.Visible;
            CloseButton.IsCancel = value != null;
        }
    }
    private void CloseClick(object sender, RoutedEventArgs e) => _close?.Invoke();
}
