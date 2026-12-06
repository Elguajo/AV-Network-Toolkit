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
    public partial class IpScannerView : System.Windows.Controls.UserControl
    {
        private IpScannerViewModel _vm = null!;
        private CancellationTokenSource? _draftReview;
        internal Action<Window, ProjectDevice>? AddDeviceDraft { get; set; }
        /// <summary>ADR-085: opens the profile editor for the adapter with the address; false when it did not open.</summary>
        internal Func<AdapterViewModel, string, bool>? OpenProfileDraft { get; set; }
        /// <summary>The adapter whose subnet and draft this scanner was created for.</summary>
        internal AdapterViewModel? Adapter { get; private set; }
        internal IpScannerViewModel ViewModel => _vm;

        public IpScannerView()
        {
            InitializeComponent();
            IsVisibleChanged += (_, _) =>
            {
                if (!IsVisible) _draftReview?.Cancel();
            };
        }

        // Creates the scanner state for one adapter; nothing is probed until Start.
        internal IpScannerViewModel Initialize(AdapterViewModel? adapter, Func<AdapterViewModel?> currentDraftTarget,
            ContentDialogService dialogs)
        {
            Adapter = adapter;
            _vm = new IpScannerViewModel(adapter?.Info,
                adapter == null ? null : row => ReviewDraftAsync(row, adapter, currentDraftTarget, dialogs));
#if DEBUG
            if (Helpers.DemoMode.IsActive) Helpers.DemoMode.FillScanResults(_vm);
#endif
            DataContext = _vm;
            return _vm;
        }

        /// <summary>Cancels a pending review and stops scanning and monitoring. Called once by the host.</summary>
        internal void Shutdown()
        {
            _draftReview?.Cancel();
            _vm.Shutdown();
        }

        private async Task ReviewDraftAsync(ScanResult row, AdapterViewModel adapter, Func<AdapterViewModel?> currentDraftTarget,
            ContentDialogService dialogs)
        {
            if (_draftReview != null) return;
            if (!ReferenceEquals(adapter, currentDraftTarget()))
            {
                _vm.StatusText = Loc.Get("Scanner.DraftTargetChanged");
                return;
            }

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

            using var review = new CancellationTokenSource();
            _draftReview = review;
            var token = review.Token;
            try
            {
                if (await dialogs.ShowAsync(dialog, token) != ContentDialogResult.Primary || token.IsCancellationRequested)
                    return;
                if (!ReferenceEquals(adapter, currentDraftTarget()) || !ReferenceEquals(row, _vm.SelectedResult))
                {
                    _vm.StatusText = Loc.Get("Scanner.DraftTargetChanged");
                    return;
                }
                // The editor may ask to discard an edited draft first; a refusal keeps it and opens nothing.
                if (OpenProfileDraft?.Invoke(adapter, row.IpAddress) == true)
                    _vm.StatusText = Loc.Format("Scanner.DraftStaged", adapter.Name);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            finally { _draftReview = null; }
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
            if (Window.GetWindow(this) is not { } owner) return;
            AddDeviceDraft?.Invoke(owner, new ProjectDevice
            {
                Ip = row.IpAddress,
                Name = string.IsNullOrWhiteSpace(row.HostName) ? row.IpAddress : row.HostName
            });
        }
    }
}
