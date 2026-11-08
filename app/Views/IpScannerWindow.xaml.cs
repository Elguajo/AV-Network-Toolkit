using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;
using Wpf.Ui;
using Wpf.Ui.Controls;

namespace NetworkProfileManager.Views
{
    public partial class IpScannerWindow : Wpf.Ui.Controls.FluentWindow
    {
        private readonly IpScannerViewModel _vm;
        private readonly ContentDialogService _dialogs = new();
        private readonly CancellationTokenSource _lifetime = new();
        private bool _reviewing;
        internal Action<Window, ProjectDevice>? AddDeviceDraft { get; init; }

        internal IpScannerWindow(AdapterViewModel? adapter, Func<AdapterViewModel?> currentDraftTarget)
        {
            InitializeComponent();
            _dialogs.SetDialogHost(DraftDialogHost);
            _vm = new IpScannerViewModel(adapter?.Info,
                adapter == null ? null : row => ReviewDraftAsync(row, adapter, currentDraftTarget));
#if DEBUG
            if (Helpers.DemoMode.IsActive) Helpers.DemoMode.FillScanResults(_vm);
#endif
            DataContext = _vm;

            Closed += (_, _) =>
            {
                _lifetime.Cancel();
                _lifetime.Dispose();
                _vm.Shutdown();
            };
        }

        private async Task ReviewDraftAsync(ScanResult row, AdapterViewModel adapter, Func<AdapterViewModel?> currentDraftTarget)
        {
            if (_reviewing) return;
            if (!ReferenceEquals(adapter, currentDraftTarget()))
            {
                _vm.StatusText = Loc.Get("Scanner.DraftTargetChanged");
                return;
            }

            var reviewedDraft = (adapter.EditIp, adapter.EditIsDhcp);
            var token = _lifetime.Token;
            var dialog = new ContentDialog
            {
                Title = Loc.Get("Scanner.StageTitle"),
                Content = new System.Windows.Controls.TextBlock
                {
                    Text = Loc.Format("Scanner.StageReview", row.IpAddress, adapter.Name),
                    TextWrapping = TextWrapping.Wrap
                },
                PrimaryButtonText = Loc.Get("Scanner.StageConfirm"),
                CloseButtonText = Loc.Get("Common.Cancel"),
                DefaultButton = ContentDialogButton.Close
            };
            dialog.Loaded += (_, _) => dialog.Dispatcher.BeginInvoke(DispatcherPriority.Input,
                new Action(() => dialog.MoveFocus(new TraversalRequest(FocusNavigationDirection.Last))));

            _reviewing = true;
            try
            {
                if (await _dialogs.ShowAsync(dialog, token) != ContentDialogResult.Primary || token.IsCancellationRequested)
                    return;
                if (!ReferenceEquals(adapter, currentDraftTarget()) || !ReferenceEquals(row, _vm.SelectedResult)
                    || reviewedDraft != (adapter.EditIp, adapter.EditIsDhcp))
                {
                    _vm.StatusText = Loc.Get("Scanner.DraftTargetChanged");
                    return;
                }
                adapter.EditIp = row.IpAddress;
                adapter.EditIsStatic = true;
                _vm.StatusText = Loc.Format("Scanner.DraftStaged", adapter.Name);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            finally { _reviewing = false; }
        }

        // Copy a single IP address from the inline button inside the DataGrid row
        private void CopyIp_Click(object sender, RoutedEventArgs e)
        {
            if (sender is System.Windows.FrameworkElement fe && fe.Tag is string ip && !string.IsNullOrEmpty(ip))
            {
                ReportCopy(sender, ip, ip);
            }
        }

        private void CopySelected_Click(object sender, RoutedEventArgs e)
        {
            if (_vm.SelectedResult == null) return;
            var r = _vm.SelectedResult;
            string text = $"{r.IpAddress}\t{(r.IsOnline ? "Online" : "Offline")}\t{r.FoundByLabel}\t" +
                          $"{r.ResponseTimeLabel}\t{r.HostName}\t{r.DeviceType}\t{r.MacAddress}";
            ReportCopy(sender, text, r.IpAddress);
        }

        private void CopySelectedIp_Click(object sender, RoutedEventArgs e)
        {
            if (_vm.SelectedResult is { IsOnline: true } row)
                ReportCopy(sender, row.IpAddress, row.IpAddress);
        }

        private void ReportCopy(object sender, string text, string label)
        {
            bool copied = ClipboardHelper.TrySetText(text);
            if (copied && sender is Wpf.Ui.Controls.Button { Icon: { } icon }) MotionCue.Play(icon);
            _vm.StatusText = copied ? Loc.Format("Status.Copied", label) : Loc.Get("Status.CopyFailed");
        }

        private void AddDevice_Click(object sender, RoutedEventArgs e)
        {
            if (_vm.SelectedResult is not { IsOnline: true } row || !ProjectApplyPolicy.Usable(row.IpAddress)) return;
            AddDeviceDraft?.Invoke(this, new ProjectDevice
            {
                Ip = row.IpAddress,
                Name = string.IsNullOrWhiteSpace(row.HostName) ? row.IpAddress : row.HostName
            });
        }
    }
}
