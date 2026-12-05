using System.IO;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

/// <summary>UI-PROJECT-TABS-01 / ADR-079: browser-style project tabs and session restore.</summary>
[Collection("StaticState")]
public class ProjectTabsTests : IDisposable
{
    private readonly TestDataDirectoryFixture _legacy = new();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AVNetTabs_" + Guid.NewGuid().ToString("N"));
    public ProjectTabsTests() => Directory.CreateDirectory(_root);
    public void Dispose() { Directory.Delete(_root, true); _legacy.Dispose(); }

    private sealed class Dialogs : IProjectDialogs
    {
        public string? Open, Save;
        public bool Discard = true;
        public ProjectCloseChoice Close = ProjectCloseChoice.DontSave;
        public int ClosePrompts, DiscardPrompts;
        public string? OpenPath() => Open;
        public string? ChooseFolder() => null;
        public string? SavePath(string? folder) => Save;
        public bool ConfirmDiscard() { DiscardPrompts++; return Discard; }
        public bool ConfirmDelete() => true;
        public bool ConfirmDeleteDevice() => true;
        public bool ConfirmOpenDevice(string destination, bool isHttp, bool hostMismatch, bool unlinked) => false;
        public bool ConfirmOverwrite(string path) => true;
        public ProjectCloseChoice ConfirmCloseProject(string projectName) { ClosePrompts++; return Close; }
    }

    private string SampleFile(string name, string projectName = "Example")
    {
        var path = Path.Combine(_root, name + ".avnet.json");
        new ProjectStore().Save(ProjectJsonTests.Sample() with { Project = new ProjectIdentity { Id = "p", Name = projectName } }, path);
        return path;
    }

    private string SessionRoot => Path.Combine(_root, "session");

    private (ProjectTabsViewModel Tabs, Dialogs Dialogs) Create(bool session = false, Dialogs? dialogs = null, bool keepPasswords = true)
    {
        dialogs ??= new Dialogs();
        var store = new ProjectStore();
        var first = new ProjectViewModel(dialogs, store);
        return (new ProjectTabsViewModel(first.CreateSibling, dialogs, session ? new ProjectSessionStore(SessionRoot) : null, first, store,
            () => keepPasswords), dialogs);
    }

    // Test-only placeholder credential; never a real password.
    private const string TestPassword = "Test-only-placeholder-1";

    private string FileWithPassword(string name, string projectName)
    {
        var path = Path.Combine(_root, name + ".avnet.json");
        var sample = ProjectJsonTests.Sample();
        new ProjectStore().Save(sample with
        {
            SchemaVersion = 2, Project = new ProjectIdentity { Id = "p", Name = projectName },
            Devices = sample.Devices.Select(d => d with { Password = TestPassword }).ToList()
        }, path);
        return path;
    }

    [Fact]
    public void NewTabOpensRightOfActiveAndStopsAtTheLimit()
    {
        var (tabs, _) = Create();
        var first = tabs.Active;
        tabs.NewTab();
        Assert.Equal(2, tabs.Tabs.Count);
        Assert.Same(tabs.Tabs[1], tabs.Active);
        tabs.Active = first;
        tabs.NewTab();
        Assert.Same(tabs.Tabs[1], tabs.Active);
        while (tabs.CanAddTab) tabs.NewTab();
        Assert.Equal(ProjectTabsViewModel.MaxTabs, tabs.Tabs.Count);
        Assert.False(tabs.NewTabCommand.CanExecute(null));
        Assert.False(tabs.Active.NewCommand.CanExecute(null));
        tabs.NewTab();
        Assert.Equal(ProjectTabsViewModel.MaxTabs, tabs.Tabs.Count);
        Assert.Equal(Loc.Format("Tabs.Limit", ProjectTabsViewModel.MaxTabs), tabs.Active.Error);
    }

    [Fact]
    public void ProjectCommandsRouteThroughTheTabs()
    {
        var (tabs, dialogs) = Create();
        var a = SampleFile("a");
        tabs.Active.NewCommand.Execute(null);
        Assert.Equal(2, tabs.Tabs.Count);
        dialogs.Open = a;
        tabs.Active.OpenCommand.Execute(null);
        Assert.Equal(2, tabs.Tabs.Count); // the new, untouched tab was reused
        Assert.Equal(a, tabs.Active.SavedPath);
        tabs.Active.OpenRecentCommand.Execute(SampleFile("b"));
        Assert.Equal(3, tabs.Tabs.Count);
    }

    [Fact]
    public void OpenReusesPristineTabAndActivatesAnAlreadyOpenFile()
    {
        var (tabs, _) = Create();
        var a = SampleFile("a");
        var b = SampleFile("b", "Second");
        Assert.True(tabs.OpenPath(a));
        Assert.Single(tabs.Tabs);
        Assert.True(tabs.OpenPath(b));
        Assert.Equal(2, tabs.Tabs.Count);
        Assert.Equal("Second", tabs.Active.ProjectName);

        Assert.True(tabs.OpenPath(a.ToUpperInvariant()));
        Assert.Equal(2, tabs.Tabs.Count);
        Assert.Equal(a, tabs.Active.SavedPath);
        Assert.Equal(Loc.Get("Tabs.AlreadyOpen"), tabs.Active.FileFeedback);
    }

    [Fact]
    public void FailedOpenKeepsTabsAndReportsOnTheActiveProject()
    {
        var (tabs, _) = Create();
        tabs.OpenPath(SampleFile("a"));
        var before = tabs.Active;
        Assert.False(tabs.OpenPath(Path.Combine(_root, "missing.avnet.json")));
        Assert.Single(tabs.Tabs);
        Assert.Same(before, tabs.Active);
        Assert.NotEmpty(before.Error);
    }

    [Fact]
    public void ClosingUnsavedAsksSaveDontSaveOrCancel()
    {
        var (tabs, dialogs) = Create();
        tabs.NewTab();
        var tab = tabs.Active;
        tab.ProjectName = "Draft";

        dialogs.Close = ProjectCloseChoice.Cancel;
        Assert.False(tabs.Close(tab));
        Assert.Contains(tab, tabs.Tabs);

        dialogs.Close = ProjectCloseChoice.Save; dialogs.Save = null; // Save dialog cancelled
        Assert.False(tabs.Close(tab));
        Assert.Contains(tab, tabs.Tabs);

        dialogs.Save = Path.Combine(_root, "saved.avnet.json");
        Assert.True(tabs.Close(tab));
        Assert.DoesNotContain(tab, tabs.Tabs);
        Assert.Equal("Draft", new ProjectStore().Open(dialogs.Save).Data.Project.Name);

        tabs.NewTab();
        tabs.Active.ProjectName = "Lost";
        dialogs.Close = ProjectCloseChoice.DontSave;
        Assert.True(tabs.Close(tabs.Active));
        Assert.Equal(4, dialogs.ClosePrompts);
    }

    [Fact]
    public void ClosingTheLastTabLeavesAnEmptyProjectAndNoPromptForPristineTabs()
    {
        var (tabs, dialogs) = Create();
        var only = tabs.Active;
        Assert.True(tabs.Close(only));
        Assert.Single(tabs.Tabs);
        Assert.NotSame(only, tabs.Active);
        Assert.True(tabs.Active.IsPristine);
        Assert.Equal(0, dialogs.ClosePrompts);
    }

    [Fact]
    public void ClosingActiveTabActivatesItsRightNeighbourThenLeft()
    {
        var (tabs, _) = Create();
        var first = tabs.Active;
        tabs.NewTab(); var second = tabs.Active;
        tabs.NewTab(); var third = tabs.Active;
        tabs.Active = second;
        tabs.Close(second);
        Assert.Same(third, tabs.Active);
        tabs.Close(third);
        Assert.Same(first, tabs.Active);
    }

    [Fact]
    public void RunningApplyBlocksClosingAndBulkCloseSkipsIt()
    {
        var (tabs, _) = Create();
        var applying = tabs.Active;
        applying.IsApplying = true;
        Assert.False(tabs.Close(applying));
        Assert.False(tabs.CloseTabCommand.CanExecute(applying));
        Assert.Equal(Loc.Get("Tabs.CloseBlocked"), applying.Error);

        tabs.NewTab(); var keep = tabs.Active;
        tabs.NewTab();
        Assert.True(tabs.CloseOthers(keep));
        Assert.Equal(new[] { applying, keep }, tabs.Tabs);
        Assert.Same(keep, tabs.Active);
        Assert.Equal(Loc.Get("Tabs.CloseSkipped"), keep.Error);

        applying.IsApplying = false;
        Assert.True(tabs.Close(applying));
    }

    [Fact]
    public void CancelDuringBulkCloseStopsTheWholeOperation()
    {
        var (tabs, dialogs) = Create();
        var keep = tabs.Active;
        for (int i = 0; i < 3; i++) { tabs.NewTab(); tabs.Active.ProjectName = "Unsaved " + i; }
        dialogs.Close = ProjectCloseChoice.Cancel;
        Assert.False(tabs.CloseToRight(keep));
        Assert.Equal(4, tabs.Tabs.Count);
        Assert.Equal(1, dialogs.ClosePrompts);
    }

    [Fact]
    public void ReopenClosedRestoresTheLastClosedSavedProject()
    {
        var (tabs, _) = Create();
        var a = SampleFile("a");
        tabs.OpenPath(a);
        tabs.NewTab();
        Assert.False(tabs.HasClosedTabs);
        tabs.Close(tabs.Tabs[0]);
        Assert.True(tabs.HasClosedTabs);
        Assert.True(tabs.ReopenClosed());
        Assert.Equal(a, tabs.Active.SavedPath);
        Assert.False(tabs.ReopenClosed());
    }

    [Fact]
    public void ReopenClosedBringsBackChangesClosedWithDontSave()
    {
        var (tabs, dialogs) = Create();
        var a = SampleFile("a", "Hall");
        tabs.OpenPath(a);
        tabs.Active.ProjectName = "Hall edited";
        var revision = tabs.Active.Revision;
        tabs.NewTab();
        tabs.Active.ProjectName = "Scratch";
        dialogs.Close = ProjectCloseChoice.DontSave;
        Assert.True(tabs.Close(tabs.Tabs[0]));
        Assert.True(tabs.Close(tabs.Tabs[0])); // the last tab becomes an empty project
        Assert.True(tabs.Active.IsPristine);

        Assert.True(tabs.ReopenClosed()); // most recent first, replacing the empty project
        Assert.Equal("Scratch", Assert.Single(tabs.Tabs).ProjectName);
        Assert.True(tabs.Active.HasUnsavedChanges);
        Assert.Null(tabs.Active.SavedPath);
        Assert.True(tabs.ReopenClosed());
        Assert.Equal("Hall edited", tabs.Active.ProjectName);
        Assert.Equal(a, tabs.Active.SavedPath);
        Assert.Equal(revision, tabs.Active.Revision);
        Assert.True(tabs.Active.HasUnsavedChanges);
        Assert.Equal(2, tabs.Tabs.Count);
        Assert.False(tabs.HasClosedTabs);
        Assert.Equal("Hall", new ProjectStore().Open(a).Data.Project.Name); // nothing written by close or reopen
    }

    [Fact]
    public void ReopenedChangesForAFileOpenAgainBecomeAnUnsavedCopy()
    {
        var (tabs, dialogs) = Create();
        var a = SampleFile("a", "Hall");
        tabs.OpenPath(a);
        tabs.Active.ProjectName = "Hall edited";
        tabs.NewTab();
        dialogs.Close = ProjectCloseChoice.DontSave;
        Assert.True(tabs.Close(tabs.Tabs[0]));
        tabs.NewTab();
        tabs.OpenPath(a);
        Assert.True(tabs.ReopenClosed());
        Assert.Equal("Hall edited", tabs.Active.ProjectName);
        Assert.Null(tabs.Active.SavedPath);
        Assert.Equal(_root, tabs.Active.Folder);
        Assert.Single(tabs.Tabs, t => ProjectTabsViewModel.SamePath(t.SavedPath, a));
        Assert.Equal(Loc.Format("Tabs.ReopenedAsCopy", "Hall edited", a), tabs.SessionNotice);
    }

    [Fact]
    public void ClosedTabMemoryIsBounded()
    {
        var (tabs, _) = Create();
        for (int i = 0; i < ProjectTabsViewModel.MaxClosedTabs + 3; i++)
        {
            tabs.OpenPath(SampleFile("f" + i, "Site " + i));
            tabs.NewTab();
            Assert.True(tabs.Close(tabs.Tabs[0]));
        }
        Assert.Equal(ProjectTabsViewModel.MaxClosedTabs, tabs.ClosedCount); // the oldest are dropped
        Assert.True(tabs.ReopenClosed());
        Assert.Equal("Site " + (ProjectTabsViewModel.MaxClosedTabs + 2), tabs.Active.ProjectName); // newest first
    }

    [Fact]
    public void RenameTrimsAndIgnoresBlankNames()
    {
        var (tabs, _) = Create();
        var tab = tabs.Active;
        tab.IsRenaming = true;
        Assert.False(tab.Rename("   "));
        Assert.False(tab.IsRenaming);
        Assert.True(tab.IsPristine);
        tab.IsRenaming = true;
        Assert.True(tab.Rename("  Main hall  "));
        Assert.Equal("Main hall", tab.ProjectName);
        Assert.True(tab.HasUnsavedChanges);
        Assert.False(tab.Rename("Main hall"));
    }

    [Fact]
    public void EveryRememberedChangeSignalsTheDebouncedSave()
    {
        var (tabs, _) = Create();
        int signals = 0;
        tabs.SessionChanged += () => signals++;
        tabs.Active.ProjectName = "Edit";
        Assert.True(signals > 0);
        signals = 0;
        tabs.Active.IsRenaming = true; // view state only
        Assert.Equal(0, signals);
        tabs.NewTab();
        Assert.True(signals > 0);
    }

    [Fact]
    public void DraftsCanLeavePasswordsOutAndRestoreThemFromTheSavedFile()
    {
        var (tabs, _) = Create(session: true, keepPasswords: false);
        var withFile = FileWithPassword("kept", "Kept site");
        var willVanish = FileWithPassword("gone", "Gone site");
        tabs.OpenPath(withFile);
        tabs.Active.ProjectName = "Kept site v2";
        tabs.OpenPath(willVanish);
        tabs.Active.ProjectName = "Gone site v2";
        Assert.True(tabs.SaveSession());
        foreach (var draft in Directory.GetFiles(Path.Combine(SessionRoot, "drafts")))
            Assert.DoesNotContain(TestPassword, File.ReadAllText(draft));
        Assert.Contains("withheldPasswords", File.ReadAllText(Path.Combine(SessionRoot, "session.json")));
        File.Delete(willVanish);

        var (restored, _) = Create(session: true, keepPasswords: false);
        restored.RestoreSession();
        Assert.Equal(TestPassword, restored.Tabs[0].Devices.Single().Password); // taken from the saved file
        Assert.Null(restored.Tabs[1].Devices.Single().Password); // never invented
        Assert.Contains(Loc.Format("Tabs.NoticeItem", "Kept site v2", Loc.Format("Tabs.PasswordsFromFile", "Panel")), restored.SessionNotice);
        Assert.Contains(Loc.Format("Tabs.NoticeItem", "Gone site v2", Loc.Format("Tabs.PasswordsMissing", "Panel")), restored.SessionNotice);
    }

    [Fact]
    public void DraftsKeepPasswordsByDefault()
    {
        var (tabs, _) = Create(session: true);
        tabs.OpenPath(FileWithPassword("kept", "Kept site"));
        tabs.Active.ProjectName = "Kept site v2";
        Assert.True(tabs.SaveSession());
        Assert.Contains(TestPassword, File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(SessionRoot, "drafts")))));
        Assert.DoesNotContain("withheldPasswords", File.ReadAllText(Path.Combine(SessionRoot, "session.json")));
    }

    [Fact]
    public void EachTabKeepsItsOwnSelectionAndDocument()
    {
        var (tabs, _) = Create();
        tabs.OpenPath(SampleFile("a"));
        var first = tabs.Active;
        first.SelectedProfile = first.Profiles[1];
        tabs.OpenPath(SampleFile("b", "Second"));
        tabs.Active.ProjectName = "Edited";
        tabs.Active = first;
        Assert.Same(first.Profiles[1], first.SelectedProfile);
        Assert.Equal("Example", first.ProjectName);
        Assert.Equal("Edited", tabs.Tabs[1].ProjectName);
        Assert.True(tabs.Tabs[1].HasUnsavedChanges);
    }

    [Fact]
    public void TabsCanBeReorderedAndCycled()
    {
        var (tabs, _) = Create();
        var a = tabs.Active;
        tabs.NewTab(); var b = tabs.Active;
        tabs.NewTab(); var c = tabs.Active;
        tabs.Move(c, 0);
        Assert.Equal(new[] { c, a, b }, tabs.Tabs);
        tabs.Active = a;
        tabs.MoveActive(1);
        Assert.Equal(new[] { c, b, a }, tabs.Tabs);
        tabs.Cycle(1);
        Assert.Same(c, tabs.Active);
        tabs.Cycle(-1);
        Assert.Same(a, tabs.Active);
    }

    [Fact]
    public void SessionRestoresOrderActiveTabAndUnsavedWork()
    {
        var (tabs, dialogs) = Create(session: true);
        var clean = SampleFile("clean", "Clean site");
        var edited = SampleFile("edited", "Edited site");
        tabs.OpenPath(clean);
        tabs.OpenPath(edited);
        tabs.Active.ProjectName = "Edited site v2";
        tabs.NewTab();
        tabs.Active.ProjectName = "Never saved";
        tabs.NewTab(); // pristine: not remembered
        tabs.Active = tabs.Tabs[1];
        Assert.True(tabs.PrepareExit());
        Assert.Equal(0, dialogs.ClosePrompts + dialogs.DiscardPrompts);

        var drafts = Directory.GetFiles(Path.Combine(SessionRoot, "drafts"));
        Assert.Equal(2, drafts.Length);
        Assert.Contains(drafts, d => Path.GetFileName(d).StartsWith("Never-saved-", StringComparison.Ordinal));
        foreach (var draft in drafts) _ = ProjectJson.Parse(File.ReadAllText(draft)); // readable project JSON

        var (restored, _) = Create(session: true);
        restored.RestoreSession();
        Assert.Equal(new[] { "Clean site", "Edited site v2", "Never saved" }, restored.Tabs.Select(t => t.ProjectName));
        Assert.Same(restored.Tabs[1], restored.Active);
        Assert.False(restored.Tabs[0].HasUnsavedChanges);
        Assert.True(restored.Tabs[1].HasUnsavedChanges);
        Assert.Equal(edited, restored.Tabs[1].SavedPath);
        Assert.True(restored.Tabs[2].HasUnsavedChanges);
        Assert.Null(restored.Tabs[2].SavedPath);
        Assert.All(restored.Tabs, t => Assert.Empty(t.Error));
        Assert.False(restored.HasSessionNotice);
        Assert.Equal("Edited site", new ProjectStore().Open(edited).Data.Project.Name); // file itself untouched
    }

    [Fact]
    public void SavingOrDiscardingATabRemovesItsDraft()
    {
        var (tabs, dialogs) = Create(session: true);
        tabs.Active.ProjectName = "First";
        tabs.NewTab();
        tabs.Active.ProjectName = "Second";
        Assert.True(tabs.SaveSession());
        Assert.Equal(2, Directory.GetFiles(Path.Combine(SessionRoot, "drafts")).Length);

        dialogs.Save = Path.Combine(_root, "first.avnet.json");
        tabs.Tabs[0].SaveCommand.Execute(null);
        Assert.Single(Directory.GetFiles(Path.Combine(SessionRoot, "drafts")));

        dialogs.Close = ProjectCloseChoice.DontSave;
        Assert.True(tabs.Close(tabs.Tabs[1]));
        Assert.Empty(Directory.GetFiles(Path.Combine(SessionRoot, "drafts")));

        var (restored, _) = Create(session: true);
        restored.RestoreSession();
        Assert.Single(restored.Tabs);
        Assert.Equal(dialogs.Save, restored.Active.SavedPath);
        Assert.False(restored.Active.HasUnsavedChanges);
    }

    [Fact]
    public void MissingFileRestoresDraftAsUnsavedAndSkipsCleanTabs()
    {
        var (tabs, _) = Create(session: true);
        var dirty = SampleFile("dirty", "Dirty");
        var clean = SampleFile("clean", "Clean");
        tabs.OpenPath(dirty);
        tabs.Active.ProjectName = "Dirty v2";
        tabs.OpenPath(clean);
        Assert.True(tabs.SaveSession());
        File.Delete(dirty);
        File.Delete(clean);

        var (restored, _) = Create(session: true);
        restored.RestoreSession();
        var tab = Assert.Single(restored.Tabs);
        Assert.Equal("Dirty v2", tab.ProjectName);
        Assert.Null(tab.SavedPath);
        Assert.True(tab.HasUnsavedChanges);
        Assert.Equal(_root, tab.Folder);
        // Restore messages have their own bar, not the tab's error line.
        Assert.Empty(tab.Error);
        Assert.Contains(Loc.Format("Tabs.NoticeItem", "Dirty v2", Loc.Format("Tabs.FileMissing", dirty)), restored.SessionNotice);
        Assert.Contains(Loc.Format("Tabs.SessionSkipped", clean), restored.SessionNotice);
        restored.DismissNoticeCommand.Execute(null);
        Assert.False(restored.HasSessionNotice);
    }

    [Fact]
    public void FileChangedOnDiskKeepsDraftAndRefusesToOverwrite()
    {
        var (tabs, _) = Create(session: true);
        var path = SampleFile("site", "Original");
        tabs.OpenPath(path);
        tabs.Active.ProjectName = "My unsaved edit";
        Assert.True(tabs.SaveSession());
        var newer = ProjectJsonTests.Sample() with { Project = new ProjectIdentity { Id = "p", Name = "Colleague edit" } };
        var revision = new ProjectStore().Open(path).Revision;
        new ProjectStore().Save(newer, path, revision);

        var (restored, _) = Create(session: true);
        restored.RestoreSession();
        var tab = restored.Active;
        Assert.Equal("My unsaved edit", tab.ProjectName);
        Assert.True(tab.HasUnsavedChanges);
        Assert.Equal(Loc.Format("Tabs.NoticeItem", "My unsaved edit", Loc.Format("Tabs.FileChanged", path)), restored.SessionNotice);
        Assert.Empty(tab.Error);
        tab.SaveCommand.Execute(null);
        Assert.NotEmpty(tab.Error);
        Assert.Equal("Colleague edit", new ProjectStore().Open(path).Data.Project.Name);
    }

    [Fact]
    public void DamagedSessionIsSetAsideAndStartupContinues()
    {
        Directory.CreateDirectory(SessionRoot);
        File.WriteAllText(Path.Combine(SessionRoot, "session.json"), "{ not json");
        var (tabs, _) = Create(session: true);
        tabs.RestoreSession();
        Assert.Single(tabs.Tabs);
        Assert.True(tabs.Active.IsPristine);
        Assert.Equal(Loc.Get("Tabs.SessionDamaged"), tabs.SessionNotice);
        Assert.Empty(tabs.Active.Error);
        Assert.False(File.Exists(Path.Combine(SessionRoot, "session.json")));
        Assert.Single(Directory.GetFiles(SessionRoot, "session.damaged-*.json"));
    }

    [Fact]
    public void SessionIndexRejectsDraftPathsOutsideTheDraftsFolder()
    {
        Directory.CreateDirectory(SessionRoot);
        File.WriteAllText(Path.Combine(SessionRoot, "session.json"),
            "{\"version\":1,\"active\":0,\"tabs\":[{\"draftId\":\"0123456789abcdef0123456789abcdef\",\"path\":null,\"revision\":null," +
            "\"dirty\":true,\"folder\":null,\"name\":\"x\",\"draftFile\":\"..\\\\..\\\\evil-01234567.avnet.json\"}]}");
        var store = new ProjectSessionStore(SessionRoot);
        Assert.Null(store.Read(out var damaged));
        Assert.True(damaged);
    }

    [Fact]
    public void SessionIndexRejectsWithheldPasswordsWithoutADraft()
    {
        Directory.CreateDirectory(SessionRoot);
        File.WriteAllText(Path.Combine(SessionRoot, "session.json"),
            "{\"version\":1,\"active\":0,\"tabs\":[{\"draftId\":\"0123456789abcdef0123456789abcdef\",\"path\":\"" +
            Path.Combine(_root, "a.avnet.json").Replace("\\", "\\\\") + "\",\"revision\":null," +
            "\"dirty\":false,\"folder\":null,\"name\":\"x\",\"draftFile\":null,\"withheldPasswords\":[\"device\"]}]}");
        Assert.Null(new ProjectSessionStore(SessionRoot).Read(out var damaged));
        Assert.True(damaged);
    }

    [Fact]
    public void FailedSessionWriteFallsBackToSavePrompts()
    {
        Directory.CreateDirectory(SessionRoot);
        File.WriteAllText(Path.Combine(SessionRoot, "drafts"), "blocks the drafts folder");
        var (tabs, dialogs) = Create(session: true);
        tabs.Active.ProjectName = "Unsaved";
        dialogs.Discard = false;
        Assert.False(tabs.PrepareExit());
        Assert.Equal(1, dialogs.DiscardPrompts);
        dialogs.Discard = true;
        Assert.True(tabs.PrepareExit());
    }

    [Fact]
    public void WithoutSessionExitAsksForEachUnsavedTab()
    {
        var (tabs, dialogs) = Create();
        tabs.Active.ProjectName = "One";
        tabs.NewTab();
        tabs.Active.ProjectName = "Two";
        tabs.NewTab(); // pristine: never asked
        Assert.True(tabs.PrepareExit());
        Assert.Equal(2, dialogs.DiscardPrompts);
        dialogs.Discard = false;
        Assert.False(tabs.PrepareExit());
        Assert.Same(tabs.Tabs[0], tabs.Active);
    }

    [Fact]
    public void DraftFileNamesAreReadableAndSafe()
    {
        const string id = "0123456789abcdef0123456789abcdef";
        Assert.Equal("Hotel-Lobby-01234567.avnet.json", ProjectSessionStore.DraftFileName(id, "Hotel Lobby"));
        Assert.Equal("project-01234567.avnet.json", ProjectSessionStore.DraftFileName(id, "../\\:*"));
        Assert.Equal(40 + "-01234567.avnet.json".Length, ProjectSessionStore.DraftFileName(id, new string('a', 90)).Length);
    }
}
