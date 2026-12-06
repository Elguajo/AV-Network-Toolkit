using System.Windows.Controls;
using System.Windows.Input;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views
{
    // ADR-085: the full history lives in the main window's Fluent dialog (MainWindow.ShowHistoryAsync).
    public partial class HistoryPanel : UserControl
    {
        public HistoryPanel() => InitializeComponent();
    }

    /// <summary>
    /// What the history dialog binds to. Each action first closes the dialog, because the dialog host shows one
    /// dialog at a time and restore, details and Clear history open their own confirmation.
    /// </summary>
    internal sealed class HistoryDialogModel
    {
        internal HistoryDialogModel(AdapterViewModel adapter, ICommand revert, ICommand details, ICommand clear)
        { SelectedAdapter = adapter; RevertCommand = revert; DetailsCommand = details; ClearHistoryCommand = clear; }
        public AdapterViewModel SelectedAdapter { get; }
        public ICommand RevertCommand { get; }
        public ICommand DetailsCommand { get; }
        public ICommand ClearHistoryCommand { get; }
    }
}
