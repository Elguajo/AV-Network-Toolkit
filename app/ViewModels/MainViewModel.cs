using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Data;
using NetworkProfileManager.Commands;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.ViewModels
{
    public class MainViewModel : INotifyPropertyChanged
    {
        private readonly NetworkService _networkSvc = new NetworkService();
        private readonly HistoryRepository _historyRepo = new HistoryRepository();
        private readonly Func<List<AdapterInfo>> _getAdapters;
        private readonly LocalProfileApplyService _apply;
        private readonly bool _applyWarmUpEnabled;
        private CancellationTokenSource? _applyCancellation;
        private CancellationTokenSource? _applyWarmUp;
        private Guid? _warmUpAdapter;
        public ProjectApplyOutcome? LastApplyOutcome { get; private set; }
        public bool ConfirmApplicationExit()
        {
            CancelApplyWarmUp();
            if (!IsLoading) return true;
            _applyCancellation?.Cancel(); return false;
        }

        private AdapterViewModel? _selectedAdapter;
        private bool _isLoading;
        private bool _hasRefreshed;

        public ObservableCollection<AdapterViewModel> Adapters { get; } = new ObservableCollection<AdapterViewModel>();
        public ICollectionView VisibleAdapters { get; }
        private bool _showAllAdapters;
        public bool ShowAllAdapters
        {
            get => _showAllAdapters;
            set
            {
                if (_showAllAdapters == value) return;
                _showAllAdapters = value;
                if (!value && SelectedAdapter?.Info.IsSystemInterface == true) SelectedAdapter = null;
                VisibleAdapters.Refresh();
                OnPropertyChanged();
            }
        }
        public AdapterDiagnosticsViewModel Diagnostics { get; }

        /// <summary>
        /// Set by the view to present a Yes/No confirmation dialog for destructive
        /// actions. Network changes fail closed when no handler is installed.
        /// The existing non-network delete helper retains its prior default.
        /// </summary>
        public Func<string, string, Task<bool>>? ConfirmHandler { get; set; }
        internal Func<string, bool, Task<bool>>? ConfirmImportHandler { get; set; }
        /// <summary>Opens a project file chosen through the shared Import (ADR-078).</summary>
        internal Action<string>? ImportProjectHandler { get; set; }
        internal Func<ApplyConfirmation, Task<bool>>? ApplyConfirmHandler { get; set; }
        /// <summary>ADR-081: profiles belong to projects; the window supplies the active tab's project.</summary>
        internal Func<ProjectViewModel?>? ActiveProjectProvider { get; set; }

        /// <summary>Ctrl+1..Ctrl+5 address the first five profiles of the active project.</summary>
        public const int HotkeyProfileCount = 5;

        public AdapterViewModel? SelectedAdapter
        {
            get => _selectedAdapter;
            set
            {
                // Refresh() re-selects the same adapter after every apply; that is
                // not a change and must not reset the page (scroll, fade).
                if (ReferenceEquals(_selectedAdapter, value)) return;
                if (_warmUpAdapter.HasValue && (!Guid.TryParse(value?.Info.Id, out var selectedId) || selectedId != _warmUpAdapter))
                    CancelApplyWarmUp();
                if (_selectedAdapter != null) _selectedAdapter.PropertyChanged -= SelectedAdapterChanged;
                _selectedAdapter = value;
                if (_selectedAdapter != null) _selectedAdapter.PropertyChanged += SelectedAdapterChanged;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ApplyTargetLabel));
                OnPropertyChanged(nameof(ApplyOnceLabel));
                OnPropertyChanged(nameof(CanTargetSelectedAdapter));
            }
        }

        public string StorageError { get; private set; } = "";

        public bool IsLoading
        {
            get => _isLoading;
            set { _isLoading = value; OnPropertyChanged(); }
        }

        private string _applyProgress = "";
        public string ApplyProgress
        {
            get => _applyProgress;
            private set { _applyProgress = value; OnPropertyChanged(); }
        }

        public string ApplyTargetLabel => Helpers.Loc.Format("Workspace.ApplyTo", SelectedAdapter?.Name ?? "—");
        /// <summary>ADR-085: the profile editor's "Apply once to {adapter}" button.</summary>
        public string ApplyOnceLabel => Helpers.Loc.Format("Profiles.ApplyOnceTo", SelectedAdapter?.Name ?? "—");

        internal async Task WarmUpApplyForAdapterAsync(AdapterViewModel adapter)
        {
            if (!_applyWarmUpEnabled || IsLoading || !VisibleAdapters.Contains(adapter) || !Guid.TryParse(adapter.Info.Id, out var id)
                || id == Guid.Empty || _warmUpAdapter == id) return;

            CancelApplyWarmUp();
            using var warmUp = new CancellationTokenSource();
            _applyWarmUp = warmUp;
            _warmUpAdapter = id;
            try { await _apply.WarmUpAsync(id, warmUp.Token); }
            catch (OperationCanceledException) when (warmUp.IsCancellationRequested) { }
            catch (Exception e) when (e is System.IO.IOException or System.IO.InvalidDataException
                or System.Text.Json.JsonException or InvalidOperationException)
            { if (ReferenceEquals(_applyWarmUp, warmUp)) _warmUpAdapter = null; }
            finally { if (ReferenceEquals(_applyWarmUp, warmUp)) _applyWarmUp = null; }
        }

        private void CancelApplyWarmUp()
        {
            _warmUpAdapter = null;
            _applyWarmUp?.Cancel();
        }

        public bool CanTargetSelectedAdapter => Guid.TryParse(SelectedAdapter?.Info.Id, out var id) && id != Guid.Empty;
        private void SelectedAdapterChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName != nameof(AdapterViewModel.Name)) return;
            OnPropertyChanged(nameof(ApplyTargetLabel));
            OnPropertyChanged(nameof(ApplyOnceLabel));
        }

        public ICommand RefreshCommand { get; }
        public ICommand ApplyCommand { get; }
        public ICommand PingCommand { get; }
        public ICommand RevertCommand { get; }
        public ICommand ClearHistoryCommand { get; }
        public ICommand ApplyPresetCommand { get; }
        public ICommand ImportProfilesCommand { get; }

        /// <summary>Vendor subnet shortcuts shown in the edit bar's preset menu.</summary>
        public IReadOnlyList<VendorPreset> VendorPresets => VendorPreset.All;

        public MainViewModel() : this(null, AdapterDiagnosticsViewModel.Create()) { }

        internal MainViewModel(Func<List<AdapterInfo>>? getAdapters, AdapterDiagnosticsViewModel? diagnostics = null, LocalProfileApplyService? apply = null)
        {
            VisibleAdapters = new ListCollectionView(Adapters)
            { Filter = item => ShowAllAdapters || !((AdapterViewModel)item).Info.IsSystemInterface };
            _apply = apply ?? LocalProfileApplyService.Create();
            _applyWarmUpEnabled = apply != null || getAdapters == null;
            Diagnostics = diagnostics ?? AdapterDiagnosticsViewModel.Create(persist: false);
            _getAdapters = getAdapters ?? _networkSvc.GetAdapters;
            RefreshCommand = new RelayCommand(_ => Refresh());
            ApplyCommand = new RelayCommand(
                async _ => await ApplyAsync(),
                _ => SelectedAdapter != null && SelectedAdapter.IsEditValid && !IsLoading);
            PingCommand = new RelayCommand(
                async _ => await DoPingAsync(),
                _ => Diagnostics.CanPing);
            RevertCommand = new RelayCommand(
                async p => await RevertAsync(p as HistoryEntry),
                p => p is HistoryEntry h && (h.WasDhcp || !string.IsNullOrEmpty(h.OldIp)) && !IsLoading);
            ClearHistoryCommand = new RelayCommand(
                async _ => await ClearHistoryAsync(),
                _ => SelectedAdapter != null && !IsLoading);
            ApplyPresetCommand = new RelayCommand(
                p => ApplyPreset(p as VendorPreset),
                _ => SelectedAdapter != null && !IsLoading);
            ImportProfilesCommand = new RelayCommand(
                async _ => await ImportProfilesAsync(),
                _ => !IsLoading && ActiveProjectProvider?.Invoke() != null);

            Refresh();
        }

        // ── Refresh ─────────────────────────────────────────────────
        public void Refresh()
        {
            var selectedId = _selectedAdapter?.Info.Id;
            var adapters = _getAdapters();

            foreach (var info in adapters)
            {
                var existing = Adapters.FirstOrDefault(a => a.Info.Id == info.Id);
                if (existing != null)
                {
                    existing.UpdateInfo(info);
                    if (!IsLoading)
                    {
                        try
                        {
                            var history = _historyRepo.Load(info.Id);
                            existing.History.Clear(); foreach (var h in history) existing.History.Add(h);
                        }
                        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
                        { StorageError = Loc.Get("Storage.ReadFailed"); NotificationService.Error(StorageError); }
                    }
                }
                else
                {
                    var history = new List<HistoryEntry>();
                    try { history = _historyRepo.Load(info.Id); }
                    catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
                    { StorageError = Loc.Get("Storage.ReadFailed"); NotificationService.Error(StorageError); }

                    var vm = new AdapterViewModel(info, new ObservableCollection<HistoryEntry>(history));
                    Adapters.Add(vm);
                }
            }

            var ids = adapters.Select(a => a.Id).ToHashSet();
            for (int i = Adapters.Count - 1; i >= 0; i--)
                if (!ids.Contains(Adapters[i].Info.Id))
                    Adapters.RemoveAt(i);

            if (SelectedAdapter?.Info.IsSystemInterface == true && !ShowAllAdapters) SelectedAdapter = null;
            VisibleAdapters.Refresh();
            SelectedAdapter = !_hasRefreshed && selectedId == null
                ? VisibleAdapters.Cast<AdapterViewModel>().FirstOrDefault()
                : VisibleAdapters.Cast<AdapterViewModel>().FirstOrDefault(a => a.Info.Id == selectedId);
            _hasRefreshed = true;

        }

        /// <summary>
        /// Shared apply pipeline. Captures the target adapter as a local so a
        /// mid-apply selection change cannot redirect the typed request or its history.
        /// </summary>
        private async Task ApplyCoreAsync(AdapterViewModel adapter, string profileName, IpProfile? profile, ApplyIntent? intent,
            HistoryEntry? recovery = null, bool savedProfile = false, bool forceReapply = false)
        {
            if (IsLoading) return;
            CancelApplyWarmUp();
            ApplyProgress = Loc.Get("MainWindow.BusyCheckingApply");
            IsLoading = true; LastApplyOutcome = null;
            using var cancellation = new CancellationTokenSource();
            _applyCancellation = cancellation;
            string adapterId = adapter.Info.Id;
            async Task<bool> ReviewAsync(Func<Task<bool>> review)
            {
                ApplyProgress = Loc.Get("MainWindow.BusyCheckingApply");
                bool accepted = await review();
                if (accepted) ApplyProgress = Loc.Get("MainWindow.BusyApplying");
                return accepted;
            }
            try
            {
                Func<string, Task<bool>> confirmText = review => ReviewAsync(() => ConfirmHandler?.Invoke(
                    Loc.Get(recovery == null ? "Apply.RequestReview" : "Apply.Recovery"), review) ?? Task.FromResult(false));
                Func<ApplyConfirmation, Task<bool>>? confirmSummary = ApplyConfirmHandler is { } confirm ? review => ReviewAsync(() => confirm(review)) : null;
                bool skipMatching = savedProfile && !forceReapply;
                var result = intent != null
                    ? await _apply.RunAsync(adapterId, intent, confirmText, cancellation.Token, confirmSummary, skipMatching)
                    : await _apply.RunAsync(adapterId, profile ?? new IpProfile(), recovery, confirmText, cancellation.Token, confirmSummary, skipMatching);
                if (result.Outcome == null) return;
                LastApplyOutcome = result.Outcome;
                DiagnosticLog.Write("Apply.Outcome", $"operation={result.Request.OperationId} state={result.Outcome.State} stage={result.Outcome.Stage}");
                if (result.AlreadyMatched)
                {
                    NotificationService.Info(Loc.Get(result.Outcome.Stage switch
                    {
                        "AlreadyMatchedOffline" => "LocalApply.AlreadyMatchedOffline",
                        "AlreadyMatchedDhcp" => "LocalApply.AlreadyMatchedDhcp",
                        "AlreadyMatchedAddressReady" => "LocalApply.AlreadyMatchedAddressReady",
                        _ => "LocalApply.AlreadyMatched"
                    }));
                    return;
                }
                if (result.Outcome.State == ProjectApplyState.Complete)
                {
                    bool historyFailed = false;
                    if (recovery == null)
                    {
                        var before = result.Request.Before;
                        var address = before.Dhcp ? before.Addresses.SingleOrDefault() : ProjectApplyPolicy.ConfiguredAddress(before);
                        int mask = address == null ? 0 : unchecked((int)(uint.MaxValue << (32 - address.PrefixLength)));
                        var entry = new HistoryEntry
                        {
                            AdapterId = before.Identity.Id.ToString(), AdapterName = before.Identity.Alias,
                            OldIp = address?.Address ?? "", OldSubnet = address == null ? "" : new System.Net.IPAddress(BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(mask))).ToString(),
                            OldGateway = before.Routes.SingleOrDefault(r => r.Store == (ProjectApplyPolicy.IsKnownOffline(before) && !before.Dhcp ? "persistent" : "active") && r.Destination == "0.0.0.0/0")?.NextHop ?? "",
                            NewIp = result.Request.Desired.Mode == "dhcp" ? "DHCP" : result.Request.Desired.Address!,
                            WasDhcp = before.Dhcp, IsDhcp = result.Request.Desired.Mode == "dhcp", ProfileName = profileName,
                            RecoveryOperationId = result.Request.OperationId
                        };
                        try { _historyRepo.Append(adapterId, entry); adapter.History.Insert(0, entry); }
                        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException)
                        { historyFailed = true; }
                    }
                    if (historyFailed || result.Outcome.JournalUpdateFailed)
                        NotificationService.Warning(Loc.Get("LocalApply.HistoryFailed"));
                    else NotificationService.Success(Loc.Get(result.Outcome.Stage switch
                    {
                        "OfflinePolicyVerified" => "Apply.OfflinePolicyVerified",
                        "DhcpPolicyVerified" => "Apply.DhcpPolicyVerified",
                        "NetworkVerified" when savedProfile && result.Outcome.Observed?.Dad is { Connected: true, Transmits: >= 0 }
                            => "LocalApply.AddressReady",
                        _ => recovery == null ? "LocalApply.Verified"
                            : recovery.RecoveryOperationId == null ? "LocalApply.AddressOnlyRestored" : "Apply.Recovered"
                    }));
                }
                else NotificationService.Error(ApplyOutcomeText.Failure(result.Outcome)
                    + (result.Outcome.JournalUpdateFailed ? "\n" + Loc.Get("Apply.JournalWarning") : ""));
                Refresh();
            }
            catch (LocalApplyBlockedException error) { NotificationService.Error(Loc.Get(error.Code)); }
            catch (ApplyObservationException) { NotificationService.Error(Loc.Get("Apply.ObservationFailed")); }
            catch (OperationCanceledException) { NotificationService.Info(Loc.Get("Apply.State.Cancelled")); }
            catch (Exception error)
            {
                DiagnosticLog.Exception("Apply.Unexpected", error);
                NotificationService.Error(Loc.Get("Apply.Unsupported"));
            }
            finally { _applyCancellation = null; IsLoading = false; }
        }

        internal static string ErrorText(string? contextKey, string detail)
            => contextKey == null ? detail : Helpers.Loc.Format(contextKey, detail);

        internal Task ApplyAsync()
        {
            var adapter = SelectedAdapter;
            if (adapter == null) return Task.CompletedTask;
            var draft = adapter.CaptureDraft();
            return ApplyCoreAsync(adapter, draft.Name, draft, null);
        }
        /// <summary>
        /// ADR-081: every profile belongs to a project and takes the short local path to the
        /// adapter selected on the left. The profile is frozen and validated through the project
        /// first; the tab that started the apply cannot be closed until it finishes.
        /// </summary>
        internal async Task ApplyProjectProfileAsync(ProjectViewModel project, string profileId, bool forceReapply = false)
        {
            if (ProjectApplyTarget(project) is not { } adapter) return;
            var profile = project.ProfileForApply(profileId);
            if (profile == null) return;
            await ApplyFrozenProfileAsync(project, adapter, profile, savedProfile: true, forceReapply);
        }

        /// <summary>
        /// ADR-085 Apply once: applies the profile editor's frozen settings without storing them, through
        /// the same target check, confirmation, UAC, journal and history as a profile row. It always
        /// applies, like the old manual Apply. True only when the apply completed.
        /// </summary>
        internal async Task<bool> ApplyProfileOnceAsync(ProjectViewModel project, ProjectProfile profile)
        {
            if (ProjectApplyTarget(project) is not { } adapter) return false;
            return await ApplyFrozenProfileAsync(project, adapter, profile, savedProfile: false, forceReapply: true);
        }

        private AdapterViewModel? ProjectApplyTarget(ProjectViewModel project)
        {
            var adapter = SelectedAdapter;
            if (IsLoading || project.IsApplying) return null;
            if (adapter == null || !VisibleAdapters.Contains(adapter) || !CanTargetSelectedAdapter)
            { NotificationService.Error(Loc.Get("Workspace.TargetMissing")); return null; }
            return adapter;
        }

        private async Task<bool> ApplyFrozenProfileAsync(ProjectViewModel project, AdapterViewModel adapter, ProjectProfile profile,
            bool savedProfile, bool forceReapply)
        {
            ApplyIntent intent;
            try { intent = ProjectApplyPolicy.FromProfile(profile); ProjectApplyPolicy.ValidateIntent(intent); }
            catch (Exception e) when (e is ProjectValidationException or InvalidOperationException)
            { NotificationService.Error(Loc.Get("Apply.Unsupported")); return false; }
            project.IsApplying = true;
            try { await ApplyCoreAsync(adapter, profile.Name, null, intent, savedProfile: savedProfile, forceReapply: forceReapply); }
            finally { project.IsApplying = false; }
            return LastApplyOutcome is { State: ProjectApplyState.Complete };
        }

        // ── Profile import ──────────────────────────────────────────

        /// <summary>
        /// Adds profiles from a JSON file. Imported entries are validated the same way
        /// hand-typed ones are — a file is untrusted input, and an invalid address here
        /// would only fail later at netsh with a far less obvious message.
        /// </summary>
        private async Task ImportProfilesAsync()
        {
            if (ActiveProjectProvider?.Invoke() == null) return;

            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title      = Helpers.Loc.Get("Profiles.ImportTitle", "Profilleri İçe Aktar"),
                DefaultExt = ".json",
                Filter     = Helpers.Loc.Get("Profiles.JsonFilter", "JSON dosyası|*.json")
            };
            if (dlg.ShowDialog() != true) return;
            await ImportProfilesFromFileAsync(dlg.FileName);
        }

        /// <summary>
        /// Shared Import (ADR-078): a JSON array is a local profile list and goes through the
        /// preview below; a JSON object is a project file, handed to the project's own validated
        /// open path. Neither changes network settings.
        /// </summary>
        internal async Task ImportProfilesFromFileAsync(string path)
        {
            var project = ActiveProjectProvider?.Invoke();
            if (project == null) return;
            try
            {
                var json = System.IO.File.ReadAllText(path);
                if (Newtonsoft.Json.Linq.JToken.Parse(json).Type == Newtonsoft.Json.Linq.JTokenType.Object)
                {
                    if (ImportProjectHandler == null) NotificationService.Error(Loc.Get("Uxs.ImportReadFailed"));
                    else ImportProjectHandler(path);
                    return;
                }
                var incoming = Newtonsoft.Json.JsonConvert.DeserializeObject<List<IpProfile>>(json);
                if (incoming == null || incoming.Count == 0)
                {
                    NotificationService.Warning(Loc.Get("Status.ImportEmpty"));
                    return;
                }

                var original = project.Profiles.ToArray();
                var preview = PreviewImport(original.Select(p => p.Name).ToList(), incoming);
                var summary = Loc.Format("Uxs.ImportSummary", project.ProjectName, preview.Additions.Count, incoming.Count - preview.Additions.Count);
                string details = summary + "\n\n" + string.Join("\n", preview.Notes.Select(note =>
                    Loc.Format("Uxs.ImportRow", note.Row, Loc.Get(note.Reason))));
                if (ConfirmImportHandler == null) return;
                bool accepted = await ConfirmImportHandler(details, preview.Additions.Count != 0);
                if (!accepted || preview.Additions.Count == 0) return;
                if (IsLoading || !ReferenceEquals(project, ActiveProjectProvider?.Invoke()) || !project.Profiles.SequenceEqual(original))
                { NotificationService.Warning(Loc.Get("Uxs.ImportChanged")); return; }
                if (!project.TryAddProfiles(preview.Additions)) return;
                NotificationService.Success(Loc.Format("Status.ProfilesImported", preview.Additions.Count, incoming.Count - preview.Additions.Count));
            }
            catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException or Newtonsoft.Json.JsonException)
            {
                NotificationService.Error(Loc.Get("Uxs.ImportReadFailed"));
            }
        }

        /// <summary>
        /// Old local profile lists (JSON arrays) become project profiles. Entries without a name,
        /// with a duplicate name or with settings a project profile cannot hold are skipped.
        /// </summary>
        internal static (List<ProjectProfile> Additions, List<(int Row, string Reason)> Notes) PreviewImport(
            IReadOnlyCollection<string> existingNames, IReadOnlyList<IpProfile> incoming)
        {
            var additions = new List<ProjectProfile>();
            var notes = new List<(int Row, string Reason)>();
            var names = existingNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < incoming.Count; index++)
            {
                var profile = incoming[index];
                var converted = profile == null || !IsImportedProfileValid(profile) ? null : ProjectProfileConversion.TryFromIpProfile(profile);
                string? reason = profile == null || string.IsNullOrWhiteSpace(profile.Name) ? "Uxs.ImportMissingName"
                    : names.Contains(profile.Name.Trim()) ? "Uxs.ImportDuplicate"
                    : converted == null ? "Uxs.ImportInvalidAddress" : null;
                if (reason != null) { notes.Add((index + 1, reason)); continue; }
                additions.Add(converted!);
                names.Add(converted!.Name);
            }
            return (additions, notes);
        }

        private static bool IsImportedProfileValid(IpProfile p)
        {
            if (p.IsDhcp) return true;
            try
            {
                NetworkService.EnsureValidIp(p.IpAddress,  nameof(p.IpAddress));
                NetworkService.EnsureValidIp(p.SubnetMask, nameof(p.SubnetMask));
                if (!string.IsNullOrWhiteSpace(p.Gateway))
                    NetworkService.EnsureValidIp(p.Gateway, nameof(p.Gateway));
                if (!string.IsNullOrWhiteSpace(p.PrimaryDns))
                    NetworkService.EnsureValidIp(p.PrimaryDns, nameof(p.PrimaryDns));
                if (!string.IsNullOrWhiteSpace(p.SecondaryDns))
                    NetworkService.EnsureValidIp(p.SecondaryDns, nameof(p.SecondaryDns));
                return true;
            }
            catch { return false; }
        }

        /// <summary>Ctrl+1..5 — applies the Nth profile of the active project to the selected adapter.</summary>
        public async Task ApplyProfileByIndexAsync(int index)
        {
            var project = ActiveProjectProvider?.Invoke();
            if (project == null || IsLoading || index < 0 || index >= Math.Min(HotkeyProfileCount, project.Profiles.Count)) return;
            await ApplyProjectProfileAsync(project, project.Profiles[index].Id);
        }

        // ── Vendor preset ────────────────────────────────────────────
        /// <summary>
        /// Fills the edit fields from a preset. Deliberately does NOT apply — the
        /// engineer still reviews the address and presses Apply, so a mis-clicked
        /// preset can never drop the adapter off its current network by itself.
        /// </summary>
        private void ApplyPreset(VendorPreset? preset)
        {
            var adapter = SelectedAdapter;
            if (preset == null || adapter == null) return;

            if (preset.IsDhcp)
            {
                adapter.EditIsDhcp = true;
            }
            else
            {
                adapter.EditIsStatic = true;
                adapter.EditIp       = preset.IpAddress;
                adapter.EditSubnet   = preset.SubnetMask;
                adapter.EditGateway  = preset.Gateway;
            }

        }

        private async Task<bool> ConfirmAsync(string title, string message)
        {
            if (ConfirmHandler == null) return true;
            return await ConfirmHandler(title, message);
        }

        // ── Ping ─────────────────────────────────────────────────────
        private Task DoPingAsync() => Diagnostics.PingAsync();

        // ── Revert ───────────────────────────────────────────────────
        private Task RevertAsync(HistoryEntry? entry)
        {
            var adapter = SelectedAdapter;
            return adapter == null || entry == null ? Task.CompletedTask : ApplyCoreAsync(adapter, "", new IpProfile(), null, entry);
        }

        // ── Clear history ────────────────────────────────────────────
        private async Task ClearHistoryAsync()
        {
            var adapter = SelectedAdapter;
            if (adapter == null) return;

            if (!await ConfirmAsync(
                    Helpers.Loc.Get("Confirm.ClearHistoryTitle", "Geçmişi Temizle"),
                    Helpers.Loc.Get("Confirm.ClearHistoryMessage",
                        "Bu adaptörün tüm geçmiş kayıtları silinecek. Devam edilsin mi?")))
                return;

            _historyRepo.Clear(adapter.Info.Id);
            adapter.History.Clear();
            var cleared = Helpers.Loc.Get("Status.HistoryCleared", "Geçmiş temizlendi.");
            NotificationService.Info(cleared);
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string? name = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
