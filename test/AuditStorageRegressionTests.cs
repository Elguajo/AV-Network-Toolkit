using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using NetworkProfileManager.Converters;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Tests;

[Collection("StaticState")]
public sealed class AuditStorageRegressionTests : IDisposable
{
    private readonly TestDataDirectoryFixture _dir = new();
    public void Dispose() => _dir.Dispose();
    private string PathFor(string kind, string id = "fixture") => Path.Combine(_dir.Root, kind + "_" + id + ".json");
    [Theory]
    [InlineData("profiles")][InlineData("history")]
    public void CorruptionWithUnavailableBackupNeverDeletesOriginal(string kind)
    {
        var path = PathFor(kind); File.WriteAllText(path, "{broken fixture"); Directory.CreateDirectory(path + ".bak");
        Assert.Throws<InvalidDataException>(() => { if (kind == "profiles") new LegacyJsonFile().Read<IpProfile>(path); else new HistoryRepository().Load("fixture"); });
        Assert.Equal("{broken fixture", File.ReadAllText(path)); Assert.True(Directory.Exists(path + ".bak"));
    }
    // ADR-081: the app no longer writes profiles_*.json, but the same LegacyJsonFile keeps history and layout files.
    [Fact]
    public void FailedReplacePreservesOriginalAndExistingBackup()
    {
        var path = PathFor("history");
        new LegacyJsonFile().Save(path, new List<HistoryEntry> { new() { ProfileName = "Original" } });
        var original = File.ReadAllBytes(path); File.WriteAllText(path + ".bak", "preserve");
        var fail = new LegacyJsonFile(() => throw new IOException("fixture")); fail.Read<HistoryEntry>(path);
        Assert.Throws<IOException>(() => fail.Save(path, new List<HistoryEntry> { new() { ProfileName = "Changed" } }));
        Assert.Equal(original, File.ReadAllBytes(path)); Assert.Equal("preserve", File.ReadAllText(path + ".bak"));
        Assert.Empty(Directory.GetFiles(_dir.Root, "*.tmp"));
    }
    [Fact]
    public void StaleWriterCannotOverwriteNewerFileAndBackupsRemainUsable()
    {
        var path = PathFor("history");
        var first = new LegacyJsonFile(); first.Save(path, new List<HistoryEntry> { new() { ProfileName = "One" } });
        var stale = new LegacyJsonFile(); stale.Read<HistoryEntry>(path);
        first.Save(path, new List<HistoryEntry> { new() { ProfileName = "Two" } });
        Assert.Throws<IOException>(() => stale.Save(path, new List<HistoryEntry> { new() { ProfileName = "Stale" } }));
        Assert.Equal("Two", Assert.Single(first.Read<HistoryEntry>(path)).ProfileName);
        var backup = Assert.Single(Directory.GetFiles(_dir.Root, "history_*.bak")); Assert.Contains("One", File.ReadAllText(backup));
    }
    [Fact]
    public void TransientMigrationFailureRetriesWithoutOverwritingOrDeletingSources()
    {
        var legacy = Path.Combine(_dir.Root, "legacy"); Directory.CreateDirectory(Path.Combine(legacy, "data"));
        var source = Path.Combine(legacy, "data", "profiles_fixture.json"); File.WriteAllText(source, "[]");
        using (var held = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.None))
        { Assert.Equal(0, AppPaths.MigrateLegacyDataIfPresent(legacy)); Assert.False(File.Exists(Path.Combine(_dir.Root, ".migrated_v1"))); }
        Assert.Equal(1, AppPaths.MigrateLegacyDataIfPresent(legacy)); Assert.Equal("[]", File.ReadAllText(source));
        Assert.Equal("[]", File.ReadAllText(PathFor("profiles"))); Assert.Equal(0, AppPaths.MigrateLegacyDataIfPresent(legacy));
    }
    [Fact]
    public async Task OneCorruptJournalCannotHideHealthyEntriesOrEraseEvidence()
    {
        var journal = new ProjectApplyJournal(Path.Combine(_dir.Root, "journal"));
        var request = new ProjectApplyRequest(1, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(1), ProjectApplyTests.Snapshot(), ProjectApplyTests.Intent());
        await journal.BeginAsync(request, CancellationToken.None);
        var corrupt = Path.Combine(journal.DirectoryPath, Guid.NewGuid().ToString("N") + ".request.json"); File.WriteAllText(corrupt, "{");
        Assert.Equal(request.OperationId, Assert.Single(journal.ReadSnapshots()).OperationId);
        Assert.Equal(1, journal.UnreadableCount); Assert.Equal("{", File.ReadAllText(corrupt));
        Assert.Equal(request.OperationId, journal.ReadSnapshot(request.OperationId).OperationId);
    }
    [Fact]
    public void JournalsBeyondOneThousandRemainAccessibleInBoundedPages()
    {
        var journal = new ProjectApplyJournal(Path.Combine(_dir.Root, "journal")); Directory.CreateDirectory(journal.DirectoryPath);
        var request = new ProjectApplyRequest(1, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(1), ProjectApplyTests.Snapshot(), ProjectApplyTests.Intent());
        for (int i = 0; i < 1001; i++)
        {
            var item = request with { OperationId = Guid.NewGuid() };
            File.WriteAllText(Path.Combine(journal.DirectoryPath, item.OperationId.ToString("N") + ".request.json"), ProjectApplyWire.Serialize(item));
        }
        var first = journal.ReadSnapshots(0); Assert.Equal(1000, first.Count); Assert.True(journal.HasMore);
        var next = journal.ReadSnapshots(1000); Assert.Single(next); Assert.False(journal.HasMore);
        Assert.Equal(1001, first.Concat(next).Select(r => r.OperationId).Distinct().Count()); Assert.Equal(1001, Directory.GetFiles(journal.DirectoryPath).Length);
    }
    [Fact]
    public void TrayAndMainAgreeOnSecondaryDnsAndMissingEvidence()
    {
        var legacy = new IpProfile { Name = "Fixture", IpAddress = "192.0.2.10", SubnetMask = "255.255.255.0", PrimaryDns = "192.0.2.53", SecondaryDns = "192.0.2.54" };
        var profile = ProjectProfileConversion.TryFromIpProfile(legacy)!;
        var adapter = new AdapterInfo { CurrentIp = legacy.IpAddress, CurrentSubnet = legacy.SubnetMask, CurrentPrimaryDns = legacy.PrimaryDns, CurrentSecondaryDns = "192.0.2.55" };
        bool Row() => (bool)new ProfileCurrentConverter().Convert(new object[] { profile, adapter }, typeof(bool), "", CultureInfo.InvariantCulture);
        Assert.False(ProfileCurrentState.Matches(profile, adapter)); Assert.False(Row());
        adapter.CurrentSecondaryDns = legacy.SecondaryDns; Assert.True(ProfileCurrentState.Matches(profile, adapter)); Assert.True(Row());
        adapter.CurrentPrimaryDns = ""; Assert.False(ProfileCurrentState.Matches(profile, adapter)); Assert.False(Row());
    }
}
