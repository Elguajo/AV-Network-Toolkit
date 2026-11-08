using System.Linq;
using System.Windows;
using System.Windows.Controls;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views;

public partial class AdapterDiagnosticsPanel : UserControl
{
    public AdapterDiagnosticsPanel() => InitializeComponent();

    private void CopyResult_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not AdapterDiagnosticsViewModel vm) return;
        var text = vm.TcpResult?.Summary ?? vm.Results.LastOrDefault()?.Summary;
        CopyResultFeedback.Text = text == null ? Loc.Get("Uxs.DiagnosticNoObservation")
            : Loc.Get(ClipboardHelper.TrySetText(text) ? "Uxs.TestResultCopied" : "Status.CopyFailed");
    }
}
