using System.ComponentModel;
using System.Linq;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.ViewModels;

// The profile editor shown inside the workspace page (Add, Edit and "Save draft as profile").
// The draft is detached: the project document changes only when the user keeps it.
public sealed partial class ProjectViewModel
{
    private ProjectProfileEditor? _profileDraft;
    private bool _profileDraftDirty, _profileDraftIsNew, _profileDraftValidationShown;
    private string _profileDraftError = "";
    private int _profileDraftEdits, _appliedOnceEdits = -1;

    public ProjectProfileEditor? ProfileDraft => _profileDraft;
    public bool HasProfileDraft => _profileDraft != null;
    public bool ProfileDraftIsNew => _profileDraftIsNew;
    public string ProfileDraftTitle => Loc.Get(_profileDraftIsNew ? "Project.AddProfile" : "Profiles.EditHeader");
    public string ProfileDraftError { get => _profileDraftError; private set { _profileDraftError = value; Changed(); } }
    /// <summary>The open in-page draft has edits that would be lost if it closed now.</summary>
    internal bool HasProfileDraftChanges => _profileDraft != null && _profileDraftDirty;

    /// <summary>
    /// Opens the in-page editor for a new profile (profile null), an existing profile, or a new
    /// profile seeded from the manual settings. Replacing an edited draft asks first.
    /// </summary>
    public bool BeginProfileDraft(ProjectProfile? profile, ProjectProfileEditor? seed = null)
    {
        if (HasProfileDraftChanges && !_dialogs.ConfirmDiscard()) return false;
        SetProfileDraft(seed ?? new ProjectProfileEditor(profile ?? new ProjectProfile()), isNew: profile == null);
        return true;
    }

    /// <summary>Validates and stores the draft; the editor closes only when the profile was kept.</summary>
    public bool KeepProfileDraft()
    {
        if (_profileDraft is not { } draft) return false;
        _profileDraftValidationShown = true;
        draft.ShowValidation();
        if (draft.FirstInvalidField != null) { ProfileDraftError = draft.Error; return false; }
        if (!TryStoreProfile(draft)) { ProfileDraftError = Error; return false; }
        SetProfileDraft(null, isNew: false);
        return true;
    }

    /// <summary>Closes the editor; an edited draft is discarded only after the user agrees.</summary>
    public bool CancelProfileDraft()
    {
        if (HasProfileDraftChanges && !_dialogs.ConfirmDiscard()) return false;
        SetProfileDraft(null, isNew: false);
        return true;
    }

    /// <summary>
    /// ADR-085 Apply once: the open draft validated (an empty name is allowed) and frozen through the
    /// project JSON gate, without storing it in the project. Null when the draft is invalid.
    /// </summary>
    public ProjectProfile? ProfileDraftForApplyOnce()
    {
        if (_profileDraft is not { } draft) return null;
        _profileDraftValidationShown = true;
        draft.ShowValidation(nameOptional: true);
        if (draft.FirstInvalidField != null) { ProfileDraftError = draft.Error; return null; }
        ProjectProfile? frozen = null;
        Run(() =>
        {
            var profile = draft.Build();
            if (profile.Name.Length == 0) profile = profile with { Name = Loc.Get("Profiles.ApplyOnceName") };
            var probe = Current();
            probe.Profiles.RemoveAll(p => p.Id == profile.Id);
            probe.Profiles.Add(profile);
            frozen = ProjectJson.Parse(ProjectJson.Serialize(probe)).Profiles.Single(p => p.Id == profile.Id);
        });
        ProfileDraftError = frozen == null ? Error : "";
        _appliedOnceEdits = frozen == null ? -1 : _profileDraftEdits;
        return frozen;
    }

    /// <summary>
    /// Closes the editor after its settings were applied once. Nothing is stored. A draft edited
    /// after it was frozen for the apply stays open.
    /// </summary>
    public bool CloseProfileDraftAfterApply(ProjectProfileEditor applied)
    {
        if (!ReferenceEquals(_profileDraft, applied) || _appliedOnceEdits != _profileDraftEdits) return false;
        SetProfileDraft(null, isNew: false);
        return true;
    }

    private void SetProfileDraft(ProjectProfileEditor? draft, bool isNew)
    {
        _appliedOnceEdits = -1;
        if (_profileDraft != null) _profileDraft.PropertyChanged -= ProfileDraftChanged;
        _profileDraft = draft;
        _profileDraftIsNew = isNew;
        _profileDraftDirty = false;
        _profileDraftValidationShown = false;
        if (draft != null) draft.PropertyChanged += ProfileDraftChanged;
        ProfileDraftError = "";
        Changed(nameof(ProfileDraft)); Changed(nameof(HasProfileDraft)); Changed(nameof(ProfileDraftIsNew)); Changed(nameof(ProfileDraftTitle)); Changed(nameof(IsPristine));
    }

    private void ProfileDraftChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName)) return;
        _profileDraftEdits++;
        if (!_profileDraftDirty) { _profileDraftDirty = true; Changed(nameof(IsPristine)); }
        if (_profileDraftValidationShown && _profileDraft != null) ProfileDraftError = _profileDraft.Error;
    }

    // A deleted profile can no longer be edited; a replaced document drops any open draft.
    private void CloseProfileDraftFor(string profileId)
    {
        if (_profileDraft != null && !_profileDraftIsNew && _profileDraft.Id == profileId) SetProfileDraft(null, isNew: false);
    }
}
