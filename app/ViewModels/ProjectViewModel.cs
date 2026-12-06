using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using NetworkProfileManager.Commands;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.ViewModels;

public interface IProjectDialogs
{
    string? OpenPath();
    string? ChooseFolder();
    string? SavePath(string? folder);
    bool ConfirmDiscard();
    bool ConfirmDelete();
    bool ConfirmOverwrite(string path);
    bool ConfirmDeleteDevice();
    bool ConfirmOpenDevice(string destination, bool isHttp, bool hostMismatch, bool unlinked);
    // Fail closed for older/injected dialog implementations.
    bool ConfirmPasswordSave(bool initialV2, bool backupHasPassword) => false;
    IReadOnlyList<string> ReadRecentProjects() => Array.Empty<string>();
    void RememberProject(string path) { }
    void ClearRecentProjects() { }
    // Closing a project tab with unsaved changes (UI-PROJECT-TABS-01). Older dialog
    // implementations only know discard/cancel, so they never save implicitly.
    ProjectCloseChoice ConfirmCloseProject(string projectName) => ConfirmDiscard() ? ProjectCloseChoice.DontSave : ProjectCloseChoice.Cancel;
}

public enum ProjectCloseChoice { Cancel, Save, DontSave }

/// <summary>Owner of open project tabs. New/Open from any project surface go through it.</summary>
internal interface IProjectTabHost
{
    void NewTab();
    bool OpenPath(string? path);
}

public sealed partial class ProjectViewModel : INotifyPropertyChanged
{
    private readonly IProjectDialogs _dialogs;
    private readonly ProjectStore _store;
    private readonly Func<string, bool> _copyPassword;
    private NetworkProject _project = Empty();
    private ProjectSnapshot? _snapshot;
    private ProjectProfile? _selected;
    private ProjectProfileEditor _editor = new();
    private bool _documentDirty, _editorDirty;
    private bool _updatingProfiles;
    private string _error = "";
    private string _fileFeedback = "";
    private string? _folder;
    private bool _isApplying;
    private readonly IBrowserLauncher? _browserArgument;
    private readonly Func<string, bool>? _copyPasswordArgument;
    /// <summary>A new, empty project with the same dialogs, store and browser (a new tab).</summary>
    internal IProjectDialogs Dialogs => _dialogs;
    internal ProjectViewModel CreateSibling() => new(_dialogs, _store, _browserArgument, _copyPasswordArgument);
    internal int DocumentRevision { get; private set; }
    internal IProjectTabHost? TabHost { get; set; }
    /// <summary>Stable id of this tab's session draft (UI-PROJECT-TABS-01).</summary>
    internal string DraftId { get; set; } = Guid.NewGuid().ToString("N");

    public ProjectViewModel(IProjectDialogs dialogs) : this(dialogs, new ProjectStore(), new DefaultBrowserLauncher()) { }
    public ProjectViewModel(IProjectDialogs dialogs, IBrowserLauncher browser) : this(dialogs, new ProjectStore(), browser) { }
    internal ProjectViewModel(IProjectDialogs dialogs, ProjectStore store, IBrowserLauncher? browser = null, Func<string, bool>? copyPassword = null)
    {
        (_dialogs, _store) = (dialogs, store);
        (_browserArgument, _copyPasswordArgument) = (browser, copyPassword);
        _copyPassword = copyPassword ?? (value => DevicePasswordClipboard.Shared.Copy(value));
        AttachEditor();
        NewCommand = new RelayCommand(_ =>
        {
            if (TabHost != null) { TabHost.NewTab(); return; }
            Run(() => { if (CanDiscard()) Load(Empty(), null); });
        }, _ => TabHost is not ProjectTabsViewModel { CanAddTab: false });
        OpenCommand = new RelayCommand(_ =>
        {
            if (TabHost != null) { TabHost.OpenPath(_dialogs.OpenPath()); return; }
            Run(() => Open(_dialogs.OpenPath()));
        });
        OpenRecentCommand = new RelayCommand(path =>
        {
            if (TabHost != null) { TabHost.OpenPath(path as string); return; }
            Run(() => Open(path as string));
        }, path => path is string);
        ClearRecentCommand = new RelayCommand(_ => { _dialogs.ClearRecentProjects(); Changed(nameof(RecentProjects)); });
        ChooseFolderCommand = new RelayCommand(_ => Run(ChooseFolder));
        SaveAsCommand = new RelayCommand(_ => Run(() => Save(true)));
        SaveCommand = new RelayCommand(_ => Run(() => Save(false)), _ => _snapshot == null || HasUnsavedChanges);
        NewProfileCommand = new RelayCommand(_ => Run(() =>
        {
            if (_editorDirty && !_dialogs.ConfirmDiscard()) return;
            _selected = null;
            Changed(nameof(SelectedProfile));
            SetEditor(new ProjectProfile());
        }));
        KeepProfileCommand = new RelayCommand(_ => Run(KeepProfile));
        DeleteProfileCommand = new RelayCommand(_ => Run(DeleteProfile), _ => _selected != null);
        InitializeDevices(browser ?? new DefaultBrowserLauncher());
    }

    private static NetworkProject Empty() => new()
    {
        Project = new ProjectIdentity { Name = Loc.Get("Project.NewName", "New project") }
    };
    public ObservableCollection<ProjectProfile> Profiles { get; } = new();
    public string ProjectName
    {
        get => _project.Project.Name;
        set { _project = _project with { Project = _project.Project with { Name = value } }; Dirty(); Changed(); }
    }
    public string Description
    {
        get => _project.Project.Description ?? "";
        set { _project = _project with { Project = _project.Project with { Description = value } }; Dirty(); Changed(); }
    }
    public ProjectProfile? SelectedProfile
    {
        get => _selected;
        set
        {
            if (_updatingProfiles) return;
            if (ReferenceEquals(value, _selected)) return;
            if (_editorDirty && !_dialogs.ConfirmDiscard()) { Changed(); return; }
            _selected = value;
            SetEditor(value ?? new ProjectProfile());
            Changed();
        }
    }
    public ProjectProfileEditor Editor => _editor;
    public string FilePath => _snapshot?.Path ?? Loc.Get("Project.Unsaved", "Not saved");
    public string FileName => _snapshot == null ? Loc.Get("Project.Unsaved", "Not saved") : Path.GetFileName(_snapshot.Path);
    public string Folder => _folder ?? "";
    public string BackupPath => _snapshot?.BackupPath ?? "";
    public string Error { get => _error; private set { _error = value; Changed(); Changed(nameof(HasFeedback)); } }
    public string FileFeedback { get => _fileFeedback; private set { _fileFeedback = value; Changed(); Changed(nameof(HasFeedback)); } }
    public bool HasFeedback => Error.Length != 0 || FileFeedback.Length != 0 || DeviceNotice.Length != 0;
    public bool HasUnsavedChanges => _documentDirty || _editorDirty || _deviceEditorDirty;
    /// <summary>Saved file path, or null for a project that was never saved.</summary>
    public string? SavedPath => _snapshot?.Path;
    public bool IsSaved => _snapshot != null;
    /// <summary>An untouched new project: a tab that may be reused by Open.</summary>
    public bool IsPristine => _snapshot == null && !HasUnsavedChanges && !HasProfileDraftChanges && Profiles.Count == 0 && Devices.Count == 0;
    /// <summary>True while an apply started from this project is running; the tab cannot be closed.</summary>
    public bool IsApplying { get => _isApplying; internal set { if (_isApplying == value) return; _isApplying = value; Changed(); } }
    internal bool HasInlineEdits => _editorDirty || _deviceEditorDirty || HasProfileDraftChanges;
    public string TabAccessibleName => HasUnsavedChanges ? Loc.Format("Tabs.UnsavedName", ProjectName) : ProjectName;
    public string TabCloseName => Loc.Format("Tabs.CloseName", ProjectName);
    internal string? Revision => _snapshot?.Revision;
    public ICommand NewCommand { get; }
    public ICommand OpenCommand { get; }
    public ICommand OpenRecentCommand { get; }
    public ICommand ClearRecentCommand { get; }
    public IReadOnlyList<string> RecentProjects => _dialogs.ReadRecentProjects();
    public ICommand ChooseFolderCommand { get; }
    public ICommand SaveAsCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand NewProfileCommand { get; }
    public ICommand KeepProfileCommand { get; }
    public ICommand DeleteProfileCommand { get; }

    public bool CanDiscard() => !HasUnsavedChanges || _dialogs.ConfirmDiscard();
    internal bool ConfirmDiscardModalDraft() => _dialogs.ConfirmDiscard();

    // Detached modal drafts never mutate the document on Cancel or failed validation.
    public bool TryStoreProfile(ProjectProfileEditor draft)
    {
        var stored = false;
        Run(() =>
        {
            if (_editorDirty) throw new ProjectValidationException("ApplyDraft");
            var profile = draft.Build();
            var proposed = Current();
            var index = proposed.Profiles.FindIndex(p => p.Id == profile.Id);
            if (index < 0) proposed.Profiles.Add(profile); else proposed.Profiles[index] = profile;
            _ = ProjectJson.Serialize(proposed);
            _updatingProfiles = true;
            try
            {
                if (index < 0) Profiles.Add(profile); else Profiles[index] = profile;
                if (_selected?.Id == profile.Id) { _selected = profile; SetEditor(profile); Changed(nameof(SelectedProfile)); }
            }
            finally { _updatingProfiles = false; }
            RefreshDeviceDirectory(); Dirty(); FileFeedback = Loc.Get("Ux.ProfileKept"); stored = true;
        });
        return stored;
    }

    // ADR-081: imported profile lists land in the project; the whole proposal is validated once.
    internal bool TryAddProfiles(IReadOnlyList<ProjectProfile> additions)
    {
        var stored = false;
        Run(() =>
        {
            var proposed = Current();
            proposed.Profiles.AddRange(additions);
            _ = ProjectJson.Serialize(proposed);
            _updatingProfiles = true;
            try { foreach (var profile in additions) Profiles.Add(profile); }
            finally { _updatingProfiles = false; }
            RefreshDeviceDirectory(); Dirty(); FileFeedback = Loc.Get("Ux.ProfileKept"); stored = true;
        });
        return stored;
    }

    public ProjectProfile? ProfileForApply(string id)
    {
        ProjectProfile? result = null;
        Run(() =>
        {
            if (_editorDirty && _editor.Id == id) throw new ProjectValidationException("ApplyDraft");
            // Validate and deep-copy retained intent; applying never saves a draft.
            result = ProjectJson.Parse(ProjectJson.Serialize(Current())).Profiles.SingleOrDefault(p => p.Id == id)
                ?? throw new ProjectValidationException("Reference");
        });
        return result;
    }

    private void Open(string? path)
    {
        if (path == null) return;
        var snapshot = _store.Open(path); // Validate before replacing any current state.
        if (CanDiscard())
        {
            Load(snapshot.Data, snapshot);
            _dialogs.RememberProject(snapshot.Path);
            Changed(nameof(RecentProjects));
            FileFeedback = Loc.Get("Ux.Opened");
        }
    }
    /// <summary>Loads a validated file into this tab. Errors are reported on this project.</summary>
    internal bool TryOpen(string path)
    {
        var loaded = false;
        Run(() =>
        {
            var snapshot = _store.Open(path);
            Load(snapshot.Data, snapshot);
            _dialogs.RememberProject(snapshot.Path);
            Changed(nameof(RecentProjects));
            FileFeedback = Loc.Get("Ux.Opened");
            loaded = true;
        });
        return loaded;
    }
    /// <summary>Saves for a closing tab. True only when nothing unsaved remains.</summary>
    internal bool TrySave()
    {
        Run(() => Save(false));
        return Error.Length == 0 && !HasUnsavedChanges;
    }
    internal NetworkProject DraftData() => Current();
    private bool _isRenaming;
    /// <summary>View state: the tab shows its inline rename box (UI-PROJECT-TABS-02).</summary>
    public bool IsRenaming
    {
        get => _isRenaming;
        set { if (_isRenaming == value) return; _isRenaming = value; Changed(); }
    }
    /// <summary>Rename from the tab: blank or unchanged names are ignored; the project becomes unsaved like any edit.</summary>
    internal bool Rename(string? name)
    {
        IsRenaming = false;
        var trimmed = (name ?? "").Trim();
        if (trimmed.Length == 0 || trimmed == ProjectName) return false;
        ProjectName = trimmed;
        return true;
    }
    /// <summary>The saved file this project is based on (path and revision), or null.</summary>
    internal ProjectSnapshot? Snapshot => _snapshot;
    internal void ReportError(string message) { Error = message; }
    internal void ReportFeedback(string message) { FileFeedback = message; }
    /// <summary>Restores a session tab. <paramref name="snapshot"/> carries the revision the draft was based on,
    /// so a later Save still refuses to overwrite a file changed on disk.</summary>
    internal void Restore(NetworkProject data, ProjectSnapshot? snapshot, string? folder, bool dirty)
    {
        Load(data, snapshot);
        if (snapshot == null && folder != null) { _folder = folder; Changed(nameof(Folder)); }
        _documentDirty = dirty;
        Changed(nameof(HasUnsavedChanges));
    }
    private void ChooseFolder()
    {
        var folder = _dialogs.ChooseFolder();
        if (folder == null) return;
        _folder = Path.GetDirectoryName(ProjectStore.ValidatePath(Path.Combine(folder, "project.avnet.json")));
        Changed(nameof(Folder));
    }
    private void Save(bool saveAs)
    {
        if (_editorDirty) KeepProfile();
        if (_deviceEditorDirty) KeepDevice();
        var data = Current();
        _ = ProjectJson.Serialize(data);
        var initialV2 = data.SchemaVersion == 2 && (_snapshot == null || _snapshot.Data.SchemaVersion == 1);
        var path = !saveAs && !initialV2 && _snapshot != null ? _snapshot.Path : _dialogs.SavePath(_folder);
        if (path == null) return;
        path = ProjectStore.ValidatePath(path);
        var currentRevision = _store.RevisionAt(path);
        if (initialV2 && (currentRevision != null || _snapshot != null
            && string.Equals(path, _snapshot.Path, StringComparison.OrdinalIgnoreCase)))
            throw new ProjectValidationException("VersionCopyRequired");
        // For the opened file retain the revision originally opened, even after external edits.
        var expected = _snapshot != null && string.Equals(path, _snapshot.Path, StringComparison.OrdinalIgnoreCase)
            ? _snapshot.Revision : currentRevision;
        var previous = _store.InspectOverwrite(data, path, expected);
        bool backupHasPassword = previous?.Devices.Any(d => d.Password != null) == true
            || data.SchemaVersion == 2 && currentRevision != null && previous == null;
        if ((data.Devices.Any(d => d.Password != null) || backupHasPassword)
            && !_dialogs.ConfirmPasswordSave(initialV2, backupHasPassword)) return;
        if (currentRevision != null && !_dialogs.ConfirmOverwrite(path)) return;
        var saved = _store.Save(data, path, expected);
        _snapshot = saved;
        _project = data;
        _documentDirty = false;
        _dialogs.RememberProject(saved.Path);
        Changed(nameof(RecentProjects));
        _folder = Path.GetDirectoryName(saved.Path);
        Changed(nameof(FilePath)); Changed(nameof(FileName)); Changed(nameof(Folder)); Changed(nameof(BackupPath)); Changed(nameof(HasUnsavedChanges));
        Changed(nameof(SavedPath)); Changed(nameof(IsSaved));
        Saved?.Invoke(this);
        if (_deviceNoticeKey == "Device.Kept") SetDeviceNotice("");
        FileFeedback = Loc.Get("Ux.Saved");
    }
    private static NetworkProject WithCredentialVersion(NetworkProject project) =>
        project.Devices.Any(d => d.Password != null) ? project with { SchemaVersion = 2 } : project;
    private NetworkProject Current() => WithCredentialVersion(_project with { Profiles = Profiles.ToList(), Devices = Devices.ToList() });
    private void KeepProfile()
    {
        var profile = _editor.Build();
        var proposed = Current();
        var index = proposed.Profiles.FindIndex(p => p.Id == profile.Id);
        if (index >= 0) proposed.Profiles[index] = profile;
        else proposed.Profiles.Add(profile);
        _ = ProjectJson.Serialize(proposed);
        _updatingProfiles = true;
        try
        {
            if (index >= 0) Profiles[index] = profile;
            else Profiles.Add(profile);
        }
        finally { _updatingProfiles = false; }
        _selected = profile;
        SetEditor(profile);
        Changed(nameof(SelectedProfile));
        _editorDirty = false;
        RefreshDeviceDirectory();
        Dirty();
        FileFeedback = Loc.Get("Ux.ProfileKept");
    }
    private void DeleteProfile()
    {
        if (_selected == null) return;
        if (Devices.Any(d => d.ProfileId == _selected.Id) || _deviceEditor.ProfileId == _selected.Id)
            throw new ProjectValidationException("Reference");
        if (!_dialogs.ConfirmDelete()) return;
        _updatingProfiles = true;
        try { Profiles.Remove(_selected); }
        finally { _updatingProfiles = false; }
        CloseProfileDraftFor(_selected.Id);
        _selected = null;
        SetEditor(new ProjectProfile());
        Changed(nameof(SelectedProfile));
        RefreshDeviceDirectory();
        Dirty();
    }
    private void Load(NetworkProject project, ProjectSnapshot? snapshot)
    {
        DocumentRevision++;
        // Suppress selection callbacks while replacing the collection.
        _editorDirty = false;
        _selected = null;
        _project = project;
        _snapshot = snapshot;
        SetProfileDraft(null, isNew: false);
        Profiles.Clear();
        foreach (var profile in project.Profiles) Profiles.Add(profile);
        LoadDevices(project.Devices);
        _folder = snapshot == null ? _folder : Path.GetDirectoryName(snapshot.Path);
        SetEditor(new ProjectProfile());
        _documentDirty = snapshot == null;
        Changed(string.Empty);
    }
    private void SetEditor(ProjectProfile profile)
    {
        _editor.PropertyChanged -= EditorChanged;
        _editor = new ProjectProfileEditor(profile);
        AttachEditor();
        _editorDirty = false;
        Changed(nameof(Editor)); Changed(nameof(HasUnsavedChanges));
    }
    private void AttachEditor() => _editor.PropertyChanged += EditorChanged;
    private void EditorChanged(object? sender, PropertyChangedEventArgs e)
    {
        FileFeedback = "";
        _editorDirty = true;
        Changed(nameof(HasUnsavedChanges));
    }
    private void Dirty() { FileFeedback = ""; _documentDirty = true; Changed(nameof(HasUnsavedChanges)); }
    private void Run(Action action)
    {
        Error = "";
        FileFeedback = "";
        try { action(); }
        catch (ProjectValidationException ex)
        {
            Error = Loc.Get("Project.Error" + ex.Code, Loc.Get("Project.Error", "Invalid project")) + " (" + ex.Field + ")";
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
        {
            Error = Loc.Get("Project.ErrorIo", "Cannot access project file. Original/backup files have been retained.");
        }
    }
    internal event Action<ProjectViewModel>? Saved;
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? property = null)
    {
        PropertyChanged?.Invoke(this, new(property));
        if (property == nameof(HasUnsavedChanges)) PropertyChanged?.Invoke(this, new(nameof(IsPristine)));
        if (property is nameof(HasUnsavedChanges) or nameof(ProjectName))
        {
            PropertyChanged?.Invoke(this, new(nameof(TabAccessibleName)));
            PropertyChanged?.Invoke(this, new(nameof(TabCloseName)));
        }
        if (string.IsNullOrEmpty(property) || property == nameof(SelectedProfile) || property == nameof(SelectedDevice) || property == nameof(HasUnsavedChanges))
            CommandManager.InvalidateRequerySuggested();
    }
}

public sealed partial class ProjectProfileEditor : INotifyPropertyChanged
{
    private readonly string _id;
    private string _name, _mode, _alias, _address, _prefix, _gateway, _dnsMode, _dns1, _dns2;
    public ProjectProfileEditor() : this(new ProjectProfile()) { }
    public ProjectProfileEditor(ProjectProfile profile)
    {
        _id = profile.Id; _name = profile.Name; _mode = profile.Mode;
        _alias = profile.AdapterHint?.PreferredAlias ?? "";
        _address = profile.Ipv4?.Address ?? "";
        _prefix = (profile.Ipv4?.PrefixLength ?? 24).ToString(CultureInfo.InvariantCulture);
        _gateway = profile.Ipv4?.Gateway ?? "";
        _dnsMode = profile.Ipv4?.Dns.Mode ?? "leave-unchanged";
        _dns1 = profile.Ipv4?.Dns.Servers.ElementAtOrDefault(0) ?? "";
        _dns2 = profile.Ipv4?.Dns.Servers.ElementAtOrDefault(1) ?? "";
    }
    public string Id => _id;
    public string Name { get => _name; set => Set(ref _name, value); }
    public string Mode { get => _mode; set { if (_mode == value) return; Set(ref _mode, value); Changed(nameof(IsStatic)); Changed(nameof(IsDhcp)); } }
    public string Alias { get => _alias; set => Set(ref _alias, value); }
    public string Address { get => _address; set => Set(ref _address, value); }
    public string Prefix { get => _prefix; set => Set(ref _prefix, value); }
    public string Gateway { get => _gateway; set => Set(ref _gateway, value); }
    public string DnsMode { get => _dnsMode; set { if (_dnsMode == value) return; Set(ref _dnsMode, value); Changed(nameof(IsDnsStatic)); } }
    public string Dns1 { get => _dns1; set => Set(ref _dns1, value); }
    public string Dns2 { get => _dns2; set => Set(ref _dns2, value); }
    // Radio-button views: checking one sets the mode; unchecking never clears it.
    public bool IsStatic { get => Mode == "static"; set { if (value) Mode = "static"; } }
    public bool IsDhcp { get => Mode == "dhcp"; set { if (value) Mode = "dhcp"; } }
    public bool IsDnsStatic => DnsMode == "static";
    public ProjectProfile Build()
    {
        if (IsStatic && !int.TryParse(Prefix, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            throw new ProjectValidationException("Subnet", "prefixLength");
        if (IsStatic && IsDnsStatic && string.IsNullOrWhiteSpace(Dns1) && !string.IsNullOrWhiteSpace(Dns2))
            throw new ProjectValidationException("Structure", "dns.servers");
        return new ProjectProfile
        {
            Id = _id, Name = Name.Trim(), Mode = Mode,
            AdapterHint = string.IsNullOrWhiteSpace(Alias) ? null : new ProjectAdapterHint { PreferredAlias = Alias },
            Ipv4 = !IsStatic ? null : new ProjectIpv4
            {
                Address = Address.Trim(), PrefixLength = int.Parse(Prefix, CultureInfo.InvariantCulture),
                Gateway = string.IsNullOrWhiteSpace(Gateway) ? null : Gateway.Trim(),
                Dns = new ProjectDns
                {
                    Mode = DnsMode,
                    Servers = IsDnsStatic ? new[] { Dns1.Trim(), Dns2.Trim() }.Where(x => x.Length > 0).ToList() : new List<string>()
                }
            }
        };
    }
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Set(ref string field, string value, [CallerMemberName] string? property = null)
    {
        if (field == value) return;
        field = value;
        Changed(property);
        if (_showValidation) Changed(string.Empty);
    }
    private void Changed([CallerMemberName] string? property = null) => PropertyChanged?.Invoke(this, new(property));
}
