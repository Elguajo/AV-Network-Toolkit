using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using NetworkProfileManager.Commands;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.ViewModels;

/// <summary>
/// Browser-style project tabs (UI-PROJECT-TABS-01 / ADR-079). Each tab is one open project document.
/// Opening or switching tabs never changes network settings.
/// </summary>
public sealed class ProjectTabsViewModel : INotifyPropertyChanged, IProjectTabHost
{
    public const int MaxTabs = 10;
    private readonly Func<ProjectViewModel> _factory;
    private readonly IProjectDialogs _dialogs;
    private readonly ProjectSessionStore? _session;
    private readonly ProjectStore _store;
    private readonly Stack<string> _closed = new();
    private ProjectViewModel _active;

    public ProjectTabsViewModel(Func<ProjectViewModel> factory, IProjectDialogs dialogs, ProjectSessionStore? session = null,
        ProjectViewModel? initial = null, ProjectStore? store = null)
    {
        (_factory, _dialogs, _session, _store) = (factory, dialogs, session, store ?? new ProjectStore());
        _active = initial ?? factory();
        Attach(_active, 0);
        NewTabCommand = new RelayCommand(_ => NewTab(), _ => CanAddTab);
        CloseTabCommand = new RelayCommand(tab => Close(tab as ProjectViewModel ?? Active), tab => (tab as ProjectViewModel ?? Active)?.IsApplying == false);
        CloseOthersCommand = new RelayCommand(tab => CloseOthers(tab as ProjectViewModel ?? Active), _ => Tabs.Count > 1);
        CloseToRightCommand = new RelayCommand(tab => CloseToRight(tab as ProjectViewModel ?? Active),
            tab => Tabs.IndexOf(tab as ProjectViewModel ?? Active) < Tabs.Count - 1);
        ReopenClosedCommand = new RelayCommand(_ => ReopenClosed(), _ => _closed.Count > 0);
        NextTabCommand = new RelayCommand(_ => Cycle(1), _ => Tabs.Count > 1);
        PreviousTabCommand = new RelayCommand(_ => Cycle(-1), _ => Tabs.Count > 1);
        MoveLeftCommand = new RelayCommand(_ => MoveActive(-1), _ => Tabs.IndexOf(Active) > 0);
        MoveRightCommand = new RelayCommand(_ => MoveActive(1), _ => Tabs.IndexOf(Active) < Tabs.Count - 1);
    }

    public ObservableCollection<ProjectViewModel> Tabs { get; } = new();
    public ProjectViewModel Active
    {
        get => _active;
        set
        {
            if (value == null || ReferenceEquals(value, _active) || !Tabs.Contains(value)) return;
            _active = value;
            MarkSessionChanged();
            Changed();
        }
    }
    public bool CanAddTab => Tabs.Count < MaxTabs;
    public bool HasClosedTabs => _closed.Count > 0;
    /// <summary>Set whenever something the session remembers may have changed.</summary>
    public bool IsSessionChanged { get; private set; }
    public bool PersistsSession => _session != null;
    public string? DraftsDirectory => _session?.DraftsDirectory;

    public ICommand NewTabCommand { get; }
    public ICommand CloseTabCommand { get; }
    public ICommand CloseOthersCommand { get; }
    public ICommand CloseToRightCommand { get; }
    public ICommand ReopenClosedCommand { get; }
    public ICommand NextTabCommand { get; }
    public ICommand PreviousTabCommand { get; }
    public ICommand MoveLeftCommand { get; }
    public ICommand MoveRightCommand { get; }

    /// <summary>Raised for every tab that joins the strip, including the first one.</summary>
    public event Action<ProjectViewModel>? TabAdded;
    public event Action<ProjectViewModel>? TabRemoved;

    public void NewTab()
    {
        if (!CanAddTab) { Active.ReportError(Loc.Format("Tabs.Limit", MaxTabs)); return; }
        var tab = _factory();
        Attach(tab, Tabs.IndexOf(Active) + 1);
        Active = tab;
    }

    /// <summary>
    /// Open a project file: an already-open file only activates its tab; an untouched new tab is
    /// reused; otherwise the project opens in a new tab right of the active one.
    /// </summary>
    public bool OpenPath(string? path)
    {
        if (path == null) return false;
        var existing = Tabs.FirstOrDefault(t => SamePath(t.SavedPath, path));
        if (existing != null)
        {
            Active = existing;
            existing.ReportFeedback(Loc.Get("Tabs.AlreadyOpen"));
            return true;
        }
        if (Active.IsPristine && !Active.IsApplying)
        {
            var reused = Active.TryOpen(path);
            if (reused) MarkSessionChanged();
            return reused;
        }
        if (!CanAddTab) { Active.ReportError(Loc.Format("Tabs.Limit", MaxTabs)); return false; }
        var tab = _factory();
        if (!tab.TryOpen(path)) { Active.ReportError(tab.Error); return false; }
        Attach(tab, Tabs.IndexOf(Active) + 1);
        Active = tab;
        return true;
    }

    /// <summary>Close one tab. Unsaved changes ask Save / Don't save / Cancel; a running apply blocks closing.</summary>
    public bool Close(ProjectViewModel tab)
    {
        if (!Tabs.Contains(tab)) return false;
        if (tab.IsApplying)
        {
            Active = tab;
            tab.ReportError(Loc.Get("Tabs.CloseBlocked"));
            return false;
        }
        if (tab.HasUnsavedChanges && !tab.IsPristine)
        {
            Active = tab;
            switch (_dialogs.ConfirmCloseProject(tab.ProjectName))
            {
                case ProjectCloseChoice.Cancel: return false;
                case ProjectCloseChoice.Save when !tab.TrySave(): return false;
            }
        }
        Remove(tab);
        return true;
    }

    /// <summary>Close every other tab; Cancel on any prompt stops the whole operation.</summary>
    public bool CloseOthers(ProjectViewModel keep) => CloseMany(Tabs.Where(t => !ReferenceEquals(t, keep)).ToList(), keep);
    public bool CloseToRight(ProjectViewModel tab) => CloseMany(Tabs.Skip(Tabs.IndexOf(tab) + 1).ToList(), tab);

    private bool CloseMany(IReadOnlyList<ProjectViewModel> targets, ProjectViewModel keep)
    {
        int skipped = 0;
        foreach (var tab in targets)
        {
            if (tab.IsApplying) { skipped++; continue; }
            if (!Close(tab)) return false;
        }
        if (Tabs.Contains(keep)) Active = keep;
        if (skipped > 0) Active.ReportError(Loc.Get("Tabs.CloseSkipped"));
        return true;
    }

    /// <summary>Reopen the most recently closed saved project (session memory only).</summary>
    public bool ReopenClosed()
    {
        while (_closed.Count > 0)
        {
            var path = _closed.Pop();
            Changed(nameof(HasClosedTabs));
            if (Tabs.Any(t => SamePath(t.SavedPath, path))) continue;
            return OpenPath(path);
        }
        return false;
    }

    public void Cycle(int delta)
    {
        if (Tabs.Count < 2) return;
        Active = Tabs[(Tabs.IndexOf(Active) + delta % Tabs.Count + Tabs.Count) % Tabs.Count];
    }

    /// <summary>Reorder (drag and drop or Ctrl+Shift+PageUp/PageDown).</summary>
    public void Move(ProjectViewModel tab, int index)
    {
        int from = Tabs.IndexOf(tab);
        if (from < 0) return;
        index = Math.Clamp(index, 0, Tabs.Count - 1);
        if (from == index) return;
        Tabs.Move(from, index);
        MarkSessionChanged();
    }
    public void MoveActive(int delta) => Move(Active, Tabs.IndexOf(Active) + delta);

    // ── Session (owner decisions in ADR-079) ─────────────────────────────

    /// <summary>
    /// Remember every non-empty tab, with unsaved changes as readable drafts.
    /// False when the session could not be written; callers must then fall back to save prompts.
    /// </summary>
    public bool SaveSession()
    {
        if (_session == null) return false;
        try
        {
            var kept = Tabs.Where(t => !t.IsPristine).ToList();
            var entries = kept.Select(t => (new ProjectSessionTab(t.DraftId, t.SavedPath, t.Revision, t.HasUnsavedChanges,
                    t.Folder.Length == 0 ? null : t.Folder, t.ProjectName, null),
                    t.HasUnsavedChanges ? t.DraftData() : null)).ToList();
            _session.Write(Math.Max(0, kept.IndexOf(Active)), entries);
            IsSessionChanged = false;
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ProjectValidationException
            or ArgumentException or NotSupportedException or InvalidOperationException)
        { return false; }
    }

    /// <summary>Exit without prompts: keep the session. Only edits that cannot be kept, or a failed write, ask.</summary>
    public bool PrepareExit()
    {
        foreach (var tab in Tabs.Where(t => t.HasInlineEdits).ToList())
        {
            Active = tab;
            if (!_dialogs.ConfirmDiscard()) return false;
        }
        if (_session != null && SaveSession()) return true;
        foreach (var tab in Tabs.Where(t => t.HasUnsavedChanges && !t.IsPristine).ToList())
        {
            Active = tab;
            if (!tab.CanDiscard()) return false;
        }
        return true;
    }

    /// <summary>Restore the previous session. Never applies network settings.</summary>
    public void RestoreSession()
    {
        if (_session == null) return;
        var state = _session.Read(out bool damaged);
        var notes = new List<string>();
        var restored = new List<ProjectViewModel>();
        int active = 0;
        if (state != null)
        {
            foreach (var (entry, index) in state.Tabs.Take(MaxTabs).Select((e, i) => (e, i)))
            {
                var tab = RestoreTab(entry, notes);
                if (tab == null) continue;
                if (index == state.Active) active = restored.Count;
                restored.Add(tab);
            }
        }
        if (restored.Count > 0 && Tabs.Count == 1 && Tabs[0].IsPristine)
        {
            var placeholder = Tabs[0];
            foreach (var tab in restored) Attach(tab, Tabs.Count);
            Active = restored[Math.Clamp(active, 0, restored.Count - 1)];
            Detach(placeholder);
        }
        // Keep a tab's own restore message (file missing/changed) and add the session-wide one after it.
        string? summary = damaged ? Loc.Get("Tabs.SessionDamaged")
            : notes.Count > 0 ? Loc.Format("Tabs.SessionSkipped", string.Join(", ", notes)) : null;
        if (summary != null) Active.ReportError(Active.Error.Length == 0 ? summary : Active.Error + Environment.NewLine + summary);
        IsSessionChanged = false;
    }

    private ProjectViewModel? RestoreTab(ProjectSessionTab entry, List<string> notes)
    {
        NetworkProject? draft = null;
        if (entry.Dirty)
        {
            try { draft = _session!.ReadDraft(entry); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ProjectValidationException or ArgumentException)
            { draft = null; }
        }
        ProjectSnapshot? current = null;
        if (entry.Path != null)
        {
            try { current = _store.Open(entry.Path); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ProjectValidationException or ArgumentException or NotSupportedException)
            { current = null; }
        }
        var tab = _factory();
        tab.DraftId = entry.DraftId;
        if (draft != null && entry.Path == null)
            tab.Restore(draft, null, entry.Folder, dirty: true);
        else if (draft != null && current == null)
        {
            tab.Restore(draft, null, Path.GetDirectoryName(entry.Path), dirty: true);
            tab.ReportError(Loc.Format("Tabs.FileMissing", entry.Path));
        }
        else if (draft != null && current != null)
        {
            bool changedOnDisk = entry.Revision != null && entry.Revision != current.Revision;
            // Keep the original revision so Save refuses to overwrite the newer file (existing conflict protection).
            tab.Restore(draft, changedOnDisk ? current with { Revision = entry.Revision! } : current, null, dirty: true);
            if (changedOnDisk) tab.ReportError(Loc.Format("Tabs.FileChanged", entry.Path));
        }
        else if (current != null)
        {
            tab.Restore(current.Data, current, null, dirty: false);
            if (entry.Dirty) tab.ReportError(Loc.Get("Tabs.DraftLost"));
        }
        else
        {
            notes.Add(entry.Path ?? entry.Name);
            return null;
        }
        return tab;
    }

    // ── Plumbing ──────────────────────────────────────────────────────────

    private void Attach(ProjectViewModel tab, int index)
    {
        tab.TabHost = this;
        tab.PropertyChanged += TabChanged;
        tab.Saved += TabSaved;
        Tabs.Insert(Math.Clamp(index, 0, Tabs.Count), tab);
        MarkSessionChanged();
        Changed(nameof(CanAddTab));
        TabAdded?.Invoke(tab);
    }

    private void Remove(ProjectViewModel tab)
    {
        int index = Tabs.IndexOf(tab);
        if (tab.SavedPath != null) { _closed.Push(tab.SavedPath); Changed(nameof(HasClosedTabs)); }
        _session?.DeleteDraft(tab.DraftId);
        if (Tabs.Count == 1) Attach(_factory(), 1); // There is always at least one tab.
        if (ReferenceEquals(Active, tab))
        {
            var next = index + 1 < Tabs.Count ? Tabs[index + 1] : Tabs[index - 1];
            _active = next;
            Changed(nameof(Active));
        }
        Detach(tab);
        // Persist at once so a closed tab never comes back after a crash.
        if (_session != null) SaveSession();
    }

    private void Detach(ProjectViewModel tab)
    {
        Tabs.Remove(tab);
        tab.PropertyChanged -= TabChanged;
        tab.Saved -= TabSaved;
        tab.TabHost = null;
        MarkSessionChanged();
        Changed(nameof(CanAddTab));
        TabRemoved?.Invoke(tab);
    }

    private void TabChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ProjectViewModel.Error) or nameof(ProjectViewModel.FileFeedback) or nameof(ProjectViewModel.HasFeedback)
            or nameof(ProjectViewModel.IsApplying)) return;
        MarkSessionChanged();
    }
    private void TabSaved(ProjectViewModel tab)
    {
        if (_session == null) return;
        _session.DeleteDraft(tab.DraftId);
        SaveSession();
    }
    private void MarkSessionChanged() => IsSessionChanged = true;

    internal static bool SamePath(string? a, string? b)
    {
        if (a == null || b == null) return false;
        try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase); }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException) { return false; }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Changed([CallerMemberName] string? property = null)
    {
        PropertyChanged?.Invoke(this, new(property));
        CommandManager.InvalidateRequerySuggested();
    }
}
