using System;
using System.Windows;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;
using Wpf.Ui;

namespace NetworkProfileManager.Views
{
    public partial class IpScannerWindow : Wpf.Ui.Controls.FluentWindow
    {
        internal Action<Window, ProjectDevice>? AddDeviceDraft { get => View.AddDeviceDraft; init => View.AddDeviceDraft = value; }
        internal Func<AdapterViewModel, string, bool>? OpenProfileDraft { get => View.OpenProfileDraft; init => View.OpenProfileDraft = value; }

        internal IpScannerWindow(AdapterViewModel? adapter, Func<AdapterViewModel?> currentDraftTarget)
        {
            InitializeComponent();
            var dialogs = new ContentDialogService();
            dialogs.SetDialogHost(DraftDialogHost);
            DataContext = View.Initialize(adapter, currentDraftTarget, dialogs);
            Closed += (_, _) => View.Shutdown();
        }
    }
}
