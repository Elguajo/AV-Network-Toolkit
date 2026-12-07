using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using NetworkProfileManager.Helpers;
using System.Windows.Input;
using System.Windows.Threading;
using NetworkProfileManager.Commands;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace NetworkProfileManager.ViewModels
{
    // Persisted scanner settings
    internal class ScannerSettings
    {
        public string StartIp   { get; set; } = "";
        public string EndIp     { get; set; } = "";
        public int    TimeoutMs { get; set; } = 1000;
        public int    MaxParallel { get; set; } = 128;
        public bool   UseArp      { get; set; } = true;
        public bool   UseTcpProbe { get; set; } = true;

        /// <summary>Interval only — monitoring itself is deliberately not persisted, so
        /// reopening the window never silently resumes background scanning.</summary>
        public int    MonitorIntervalMinutes { get; set; } = 5;
    }

    public class IpScannerViewModel : INotifyPropertyChanged
    {
        private readonly IpScannerService _svc = new IpScannerService();
        private CancellationTokenSource? _cts;

        // Stored alongside every other app data file so it persists even under an
        // ACL-protected install (%ProgramFiles%), where exe-relative writes fail.
        private static string SettingsPath =>
            Path.Combine(AppPaths.DataDirectory, "scanner_settings.json");

        private PreservedObjectFile? _settingsStore;
        private JObject _settingsObject = new();
        private bool _settingsBlocked;
        private readonly DispatcherTimer _settingsTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
        private bool _settingsPending;
        private readonly (string Start, string End)? _suggestedRange;

        private string _startIp   = "";
        private string _endIp     = "";
        private int    _timeout   = 1000;
        private int    _parallel  = 128;
        private bool   _useArp      = true;
        private bool   _useTcpProbe = true;
        private bool   _scanning;
        private bool   _isMonitoring;
        private int    _monitorMinutes = 5;
        private bool   _baselineTaken;
        private CancellationTokenSource? _monitorCts;
        private readonly HashSet<string> _knownDevices =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private int    _progress;
        private int    _total;
        private string _statusText = Loc.Get("Common.Ready");

        public string StartIp
        {
            get => _startIp;
            set => SetRange(value, _endIp);
        }
        public string EndIp
        {
            get => _endIp;
            set => SetRange(_startIp, value);
        }
        public string RangeSummary
        {
            get
            {
                var error = IpScannerService.RangeError(_startIp, _endIp, out _, out uint count);
                return error.Length == 0 ? Loc.Format("Scanner.RangeCount", count) : error;
            }
        }
        public string SubnetContext { get; }
        public bool HasSuggestedRange => _suggestedRange.HasValue;
        public bool HasDraftTarget { get; }
        private void SetRange(string start, string end)
        {
            bool startChanged = _startIp != start;
            bool endChanged = _endIp != end;
            if (!startChanged && !endChanged) return;
            _startIp = start;
            _endIp = end;
            if (startChanged) OnPropertyChanged(nameof(StartIp));
            if (endChanged) OnPropertyChanged(nameof(EndIp));
            OnPropertyChanged(nameof(RangeSummary));
            QueueSettingsSave();
        }
        public int TimeoutMs
        {
            get => _timeout;
            set { if (_timeout == value) return; _timeout = value; OnPropertyChanged(); QueueSettingsSave(); }
        }
        public int MaxParallel
        {
            get => _parallel;
            set { if (_parallel == value) return; _parallel = value; OnPropertyChanged(); QueueSettingsSave(); }
        }
        /// <summary>ARP sweep — the main reason firewalled hosts appear at all.</summary>
        public bool UseArp
        {
            get => _useArp;
            set { if (_useArp == value) return; _useArp = value; OnPropertyChanged(); QueueSettingsSave(); }
        }
        /// <summary>TCP port probe — finds off-subnet hosts and identifies device type.</summary>
        public bool UseTcpProbe
        {
            get => _useTcpProbe;
            set { if (_useTcpProbe == value) return; _useTcpProbe = value; OnPropertyChanged(); QueueSettingsSave(); }
        }

        /// <summary>Re-sweeps on an interval and notifies when a host appears that wasn't there before.</summary>
        public bool IsMonitoring
        {
            get => _isMonitoring;
            set
            {
                if (_isMonitoring == value) return;
                _isMonitoring = value;
                OnPropertyChanged();
                if (value) StartMonitoring(); else StopMonitoring();
            }
        }

        public int MonitorIntervalMinutes
        {
            get => _monitorMinutes;
            set { if (_monitorMinutes == value) return; _monitorMinutes = value; OnPropertyChanged(); QueueSettingsSave(); }
        }
        public bool IsScanning
        {
            get => _scanning;
            set
            {
                _scanning = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsNotScanning));
                CommandManager.InvalidateRequerySuggested();
            }
        }
        public bool IsNotScanning => !_scanning;
        public int Progress
        {
            get => _progress;
            set { _progress = value; OnPropertyChanged(); OnPropertyChanged(nameof(ProgressPercent)); }
        }
        public int Total
        {
            get => _total;
            set { _total = value; OnPropertyChanged(); }
        }
        public double ProgressPercent => Total == 0 ? 0 : (double)Progress / Total * 100;
        public string StatusText
        {
            get => _statusText;
            set { _statusText = value; OnPropertyChanged(); }
        }

        public ObservableCollection<ScanResult> Results { get; } = new ObservableCollection<ScanResult>();

        private ScanResult? _selectedResult;
        public ScanResult? SelectedResult
        {
            get => _selectedResult;
            set
            {
                if (ReferenceEquals(_selectedResult, value)) return;
                _selectedResult = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasSelection));
                CommandManager.InvalidateRequerySuggested();
            }
        }
        public bool HasSelection => SelectedResult is { IsOnline: true };

        public ICommand StartCommand  { get; }
        public ICommand StopCommand   { get; }
        public ICommand ExportCommand { get; }
        public ICommand StageIpCommand { get; }
        public ICommand UseSubnetCommand { get; }

        public IpScannerViewModel() : this(null, null) { }

        internal IpScannerViewModel(AdapterInfo? adapter, Func<ScanResult, Task>? stageIp)
        {
            LoadSettings();
            if (adapter != null) _suggestedRange = IpScannerService.SuggestRange(adapter.CurrentIp, adapter.CurrentSubnet);
            SubnetContext = adapter == null ? Loc.Get("Scanner.ManualRange")
                : _suggestedRange.HasValue
                    ? Loc.Format("Scanner.AdapterSubnet", adapter.Name, IpFormat.WithPrefix(adapter.CurrentIp, adapter.CurrentSubnet))
                    : Loc.Format("Scanner.AdapterNoSuggestion", adapter.Name, IpScannerService.MaxHosts);
            if (_suggestedRange is { } initial && _startIp.Length == 0 && _endIp.Length == 0)
                (_startIp, _endIp) = initial;
            HasDraftTarget = stageIp != null;
            _settingsTimer.Tick += (_, _) => FlushSettings();

            StartCommand  = new RelayCommand(_ => StartScan(),  _ => !IsScanning);
            StopCommand   = new RelayCommand(_ => StopScan(),   _ => IsScanning);
            ExportCommand = new RelayCommand(_ => ExportCsv(),  _ => Results.Count > 0 && !IsScanning);
            StageIpCommand = new RelayCommand(async p =>
                { if (stageIp != null && p is ScanResult { IsOnline: true } row && ReferenceEquals(row, SelectedResult)) await stageIp(row); },
                p => HasDraftTarget && HasSelection && ReferenceEquals(p, SelectedResult));
            UseSubnetCommand = new RelayCommand(_ =>
                { if (IsNotScanning && _suggestedRange is { } range) SetRange(range.Start, range.End); },
                _ => HasSuggestedRange && IsNotScanning);
        }

        private void LoadSettings()
        {
            try
            {
                _settingsStore = new PreservedObjectFile(SettingsPath);
                _settingsObject = _settingsStore.Load();
                _ = PreservedObjectFile.ParseScanner(Encoding.UTF8.GetBytes(_settingsObject.ToString()));
                var s = _settingsObject.ToObject<ScannerSettings>();
                if (s == null) return;
                _startIp     = s.StartIp;
                _endIp       = s.EndIp;
                _timeout     = s.TimeoutMs;
                _parallel    = s.MaxParallel;
                _useArp      = s.UseArp;
                _useTcpProbe = s.UseTcpProbe;
                _monitorMinutes = Math.Max(1, s.MonitorIntervalMinutes);
            }
            catch { _settingsBlocked = true; StorageFeedback.Report(); }
        }

        private void QueueSettingsSave()
        {
            _settingsPending = true;
            _settingsTimer.Stop();
            _settingsTimer.Start();
        }

        internal void FlushSettings()
        {
            _settingsTimer.Stop();
            if (!_settingsPending) return;
            _settingsPending = false;
            try
            {
                if (_settingsBlocked || _settingsStore == null) throw new IOException("Storage.Damaged");
                var s = new ScannerSettings
                {
                    StartIp     = _startIp,
                    EndIp       = _endIp,
                    TimeoutMs   = _timeout,
                    MaxParallel = _parallel,
                    UseArp      = _useArp,
                    UseTcpProbe = _useTcpProbe,
                    MonitorIntervalMinutes = _monitorMinutes
                };
                var proposed = (JObject)_settingsObject.DeepClone();
                foreach (var property in JObject.FromObject(s).Properties()) proposed[property.Name] = property.Value;
                _settingsStore.Save(proposed);
                _settingsObject = proposed;
            }
            catch { StorageFeedback.Report(); }
        }

        private async void StartScan() => await RunScanAsync(announceNew: false);

        /// <summary>
        /// Runs one sweep. When <paramref name="announceNew"/> is set (monitoring mode)
        /// any host absent from the previous sweep raises a notification instead of
        /// silently appearing in the grid.
        /// </summary>
        private async Task RunScanAsync(bool announceNew)
        {
            if (!ValidateInputs()) return;

            SelectedResult = null;
            Results.Clear();
            Progress = 0;
            IsScanning = true;

            _cts = new CancellationTokenSource();
            string start = StartIp, end = EndIp;
            // AUD-10: workers fill a buffer; the UI takes what arrived every 100 ms and at the end,
            // instead of one dispatcher callback per scanned address.
            var prog = new ScanProgressBatch();
            int shown = -1;
            void ShowProgress()
            {
                var (online, current, total, changed) = prog.Drain(shown);
                if (!changed) return;
                shown = current;
                foreach (var result in online) Results.Add(result);
                Progress = current;
                Total    = total;
                StatusText = Loc.Format("Status.ScanProgress", current, total, Results.Count);
            }
            var progressTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
            progressTimer.Tick += (_, _) => ShowProgress();
            progressTimer.Start();

            try
            {
                var options = new ScanOptions
                {
                    TimeoutMs   = TimeoutMs,
                    MaxParallel = MaxParallel,
                    UseArp      = UseArp,
                    UseTcpProbe = UseTcpProbe
                };
                try { await _svc.ScanRangeAsync(start, end, options, prog, _cts.Token); }
                finally { progressTimer.Stop(); ShowProgress(); } // results and counts are complete before the summary
                var methods = Loc.Get("Uxs.ScanIcmp") + (options.UseArp ? Loc.Get("Uxs.ScanArp") : "")
                    + (options.UseTcpProbe ? Loc.Get("Uxs.ScanTcp") : "");
                StatusText = Loc.Format(Results.Count == 0 ? "Uxs.ScanNoReplies" : "Uxs.ScanReplies", Results.Count, start, end, methods);
                ReconcileKnownDevices(announceNew);
            }
            catch (OperationCanceledException)
            {
                StatusText = Loc.Format("Uxs.ScanStopped", Results.Count, start, end);
            }
            catch (Exception ex)
            {
                NotificationService.Error(ex.Message, Loc.Get("Notify.ScanError"));
                StatusText = Loc.Get("Status.ScanError");
            }
            finally
            {
                IsScanning = false;
                _cts = null;
            }
        }

        private void StopScan()
        {
            _cts?.Cancel();
            StatusText = Loc.Get("Status.ScanStopping");
        }

        // ── Monitoring ─────────────────────────────────────────────────────────

        /// <summary>
        /// Compares the sweep just finished against the previous one. Devices are keyed
        /// by MAC where known, because DHCP can hand the same device a different address
        /// — keying on IP alone would report a lease change as a new device.
        /// </summary>
        private void ReconcileKnownDevices(bool announceNew)
        {
            var current = Results.Where(r => r.IsOnline).ToList();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var r in current)
            {
                string key = string.IsNullOrEmpty(r.MacAddress) ? r.IpAddress : r.MacAddress;
                seen.Add(key);

                if (announceNew && _baselineTaken && !_knownDevices.Contains(key))
                {
                    var detail = string.IsNullOrEmpty(r.DeviceType) ? r.MacAddress : r.DeviceType;
                    NotificationService.Info(
                        string.IsNullOrEmpty(detail) ? r.IpAddress : $"{r.IpAddress} — {detail}",
                        Loc.Get("Monitor.NewDeviceTitle"));
                }
            }

            _knownDevices.Clear();
            foreach (var k in seen) _knownDevices.Add(k);
            _baselineTaken = true;
        }

        private void StartMonitoring()
        {
            StopMonitoring();
            _monitorCts = new CancellationTokenSource();
            _ = MonitorLoopAsync(_monitorCts.Token);
            StatusText = Loc.Format("Monitor.Started", MonitorIntervalMinutes);
        }

        private void StopMonitoring()
        {
            _monitorCts?.Cancel();
            _monitorCts?.Dispose();
            _monitorCts = null;
        }

        private async Task MonitorLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(Math.Max(1, MonitorIntervalMinutes)), ct)
                              .ConfigureAwait(true);
                }
                catch (OperationCanceledException) { return; }

                // Never collide with a sweep the user kicked off by hand.
                if (ct.IsCancellationRequested || IsScanning) continue;

                await RunScanAsync(announceNew: true);
            }
        }

        /// <summary>Called by the view when the window closes, so the loop cannot outlive it.</summary>
        public void Shutdown()
        {
            StopMonitoring();
            _cts?.Cancel();
            FlushSettings();
        }

        private void ExportCsv()
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title      = Loc.Get("Csv.SaveTitle"),
                FileName   = $"scan_{DateTime.Now:yyyyMMdd_HHmm}.csv",
                DefaultExt = ".csv",
                Filter     = Loc.Get("Csv.Filter")
            };
            if (dlg.ShowDialog() != true) return;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("IP,Status,FoundBy,Time(ms),Hostname,MAC,DeviceType,OpenPorts");
                foreach (var r in Results)
                    sb.AppendLine(string.Join(",",
                        Csv(r.IpAddress),
                        r.IsOnline ? "Online" : "Offline",
                        Csv(r.FoundByLabel),
                        Csv(r.ResponseTimeLabel),
                        Csv(r.HostName),
                        Csv(r.MacAddress),
                        Csv(r.DeviceType),
                        Csv(r.OpenPorts)));

                File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8);
                StatusText = Loc.Format("Status.CsvExported", dlg.FileName);
            }
            catch (Exception ex)
            {
                NotificationService.Error(ex.Message, Loc.Get("Csv.ExportError"));
                StatusText = Loc.Get("Csv.ExportError");
            }
        }

        /// <summary>
        /// Quotes a CSV field and neutralizes spreadsheet formula injection:
        /// hostnames come from attacker-influenceable reverse-DNS, so a value like
        /// "=cmd|'/c calc'!A1" must not execute when the CSV is opened in Excel.
        /// </summary>
        private static string Csv(string? value)
        {
            var s = value ?? "";
            if (s.Length > 0 && (s[0] == '=' || s[0] == '+' || s[0] == '-' || s[0] == '@'
                                 || s[0] == '\t' || s[0] == '\r'))
                s = "'" + s;
            if (s.Contains(',') || s.Contains('"') || s.Contains('\n') || s.Contains('\r'))
                s = "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private bool ValidateInputs()
        {
            var error = IpScannerService.RangeError(StartIp, EndIp, out _, out _);
            if (error.Length == 0) return true;
            StatusText = error;
            return false;
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? n = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n));
    }
}
