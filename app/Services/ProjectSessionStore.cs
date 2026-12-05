using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;

namespace NetworkProfileManager.Services;

/// <summary>One open project tab as remembered between application runs (UI-PROJECT-TABS-01).</summary>
/// <param name="DraftId">32 lowercase hex characters; stable for the tab.</param>
/// <param name="Path">Saved project file, or null for a project that was never saved.</param>
/// <param name="Revision">Revision of <paramref name="Path"/> the tab's state is based on.</param>
/// <param name="Dirty">True when <paramref name="DraftFile"/> holds unsaved changes.</param>
/// <param name="WithheldPasswords">Device ids whose password was left out of the draft (owner option); null when none.</param>
public sealed record ProjectSessionTab(string DraftId, string? Path, string? Revision, bool Dirty, string? Folder, string Name, string? DraftFile,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? WithheldPasswords = null);
public sealed record ProjectSessionState(int Version, int Active, IReadOnlyList<ProjectSessionTab> Tabs);

/// <summary>
/// Session index plus readable drafts under the user's storage root. Owner decision (ADR-079):
/// drafts are plain, indented project JSON so they can be opened in Notepad or VS Code; they may
/// contain device passwords exactly like a saved project file. Nothing here is ever logged.
/// </summary>
public sealed class ProjectSessionStore
{
    public const int Version = 1;
    private const string IndexName = "session.json";
    private const string DraftExtension = ".avnet.json";
    private const int MaxIndexBytes = 256 * 1024;
    private static readonly JsonSerializerOptions IndexOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true
    };
    private static readonly Regex DraftIdPattern = new("^[0-9a-f]{32}$", RegexOptions.CultureInvariant);
    private static readonly Regex DraftFilePattern = new(@"^[A-Za-z0-9_\-]{1,40}-[0-9a-f]{8}\.avnet\.json$", RegexOptions.CultureInvariant);

    public ProjectSessionStore(string root)
    {
        _ = ProjectStore.ValidatePath(System.IO.Path.Combine(root, IndexName));
        Root = root;
    }

    /// <summary>Session folder of the selected storage root, or null when storage is unavailable.</summary>
    internal static ProjectSessionStore? ForApplication()
    {
        try { return new ProjectSessionStore(System.IO.Path.Combine(AppPaths.DataDirectory, "project-session")); }
        catch (Exception error) when (error is IOException or InvalidOperationException or UnauthorizedAccessException or ProjectValidationException)
        { return null; }
    }

    /// <summary>
    /// Owner option (Settings): keep device passwords in drafts. On by default, matching ADR-079; "false" leaves
    /// passwords out of draft files and restores them from the saved project file where possible.
    /// </summary>
    internal const string KeepPasswordsKey = "KeepDraftPasswords";
    internal static bool KeepDraftPasswords
    {
        get => AppSettingsStore.Get(KeepPasswordsKey) != "false";
        set => AppSettingsStore.Set(KeepPasswordsKey, value ? "true" : "false");
    }

    public string Root { get; }
    public string DraftsDirectory => System.IO.Path.Combine(Root, "drafts");
    private string IndexPath => System.IO.Path.Combine(Root, IndexName);

    /// <summary>Readable draft file name: sanitized project name plus the first 8 id characters.</summary>
    public static string DraftFileName(string draftId, string projectName)
    {
        var safe = new string((projectName ?? "").Trim().Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray());
        safe = Regex.Replace(safe, "-{2,}", "-").Trim('-');
        if (safe.Length == 0) safe = "project";
        if (safe.Length > 40) safe = safe[..40].TrimEnd('-');
        return safe + "-" + draftId[..8] + DraftExtension;
    }

    /// <summary>Writes drafts first, then the index, each atomically; removes drafts no longer referenced.</summary>
    public void Write(int active, IReadOnlyList<(ProjectSessionTab Tab, NetworkProject? Draft)> tabs)
    {
        Directory.CreateDirectory(DraftsDirectory);
        var entries = new List<ProjectSessionTab>();
        foreach (var (tab, draft) in tabs)
        {
            if (!DraftIdPattern.IsMatch(tab.DraftId)) throw new ArgumentException("Invalid draft id.");
            string? file = null;
            if (draft != null)
            {
                file = DraftFileName(tab.DraftId, tab.Name);
                WriteAtomic(System.IO.Path.Combine(DraftsDirectory, file), Encoding.UTF8.GetBytes(ProjectJson.Serialize(draft)));
            }
            entries.Add(tab with { Dirty = draft != null, DraftFile = file, WithheldPasswords = draft != null ? tab.WithheldPasswords : null });
        }
        var state = new ProjectSessionState(Version, Math.Clamp(active, 0, Math.Max(0, entries.Count - 1)), entries);
        WriteAtomic(IndexPath, Encoding.UTF8.GetBytes(JsonSerializer.Serialize(state, IndexOptions) + Environment.NewLine));
        var keep = new HashSet<string>(entries.Where(e => e.DraftFile != null).Select(e => e.DraftFile!), StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.EnumerateFiles(DraftsDirectory, "*" + DraftExtension))
            if (!keep.Contains(System.IO.Path.GetFileName(path))) TryDelete(path);
    }

    /// <summary>
    /// Null when there is no session. A damaged index is kept aside (renamed, never deleted),
    /// <paramref name="damaged"/> is set and startup continues with a fresh session.
    /// </summary>
    public ProjectSessionState? Read(out bool damaged)
    {
        damaged = false;
        if (!File.Exists(IndexPath)) return null;
        try
        {
            var bytes = StorageSafety.ReadBounded(IndexPath, MaxIndexBytes);
            var text = new UTF8Encoding(false, true).GetString(bytes).TrimStart('﻿');
            var state = JsonSerializer.Deserialize<ProjectSessionState>(text, IndexOptions) ?? throw new InvalidDataException();
            if (state.Version != Version || state.Tabs == null) throw new InvalidDataException();
            foreach (var tab in state.Tabs)
            {
                if (tab == null || !DraftIdPattern.IsMatch(tab.DraftId ?? "") || tab.Name == null) throw new InvalidDataException();
                if (tab.Path != null) _ = ProjectStore.ValidatePath(tab.Path);
                if (tab.Folder != null) _ = ProjectStore.ValidatePath(System.IO.Path.Combine(tab.Folder, "project.avnet.json"));
                if (tab.Dirty != (tab.DraftFile != null)) throw new InvalidDataException();
                if (tab.DraftFile != null && (!DraftFilePattern.IsMatch(tab.DraftFile) || !tab.DraftFile.EndsWith("-" + tab.DraftId![..8] + DraftExtension, StringComparison.Ordinal)))
                    throw new InvalidDataException();
                if (tab.Path == null && tab.DraftFile == null) throw new InvalidDataException();
                if (tab.WithheldPasswords != null && (tab.DraftFile == null || tab.WithheldPasswords.Count > 1000
                    || tab.WithheldPasswords.Any(id => string.IsNullOrEmpty(id) || id.Length > 128))) throw new InvalidDataException();
            }
            if (state.Tabs.Select(t => t.DraftId).Distinct(StringComparer.Ordinal).Count() != state.Tabs.Count) throw new InvalidDataException();
            return state;
        }
        catch (Exception error) when (error is IOException or JsonException or InvalidDataException or DecoderFallbackException
            or ProjectValidationException or NotSupportedException or ArgumentException or UnauthorizedAccessException)
        {
            damaged = true;
            try { File.Move(IndexPath, System.IO.Path.Combine(Root, $"session.damaged-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6]}.json")); }
            catch (Exception move) when (move is IOException or UnauthorizedAccessException) { }
            return null;
        }
    }

    /// <summary>Reads a draft through the regular validated project parser.</summary>
    public NetworkProject ReadDraft(ProjectSessionTab tab)
    {
        if (tab.DraftFile == null || !DraftFilePattern.IsMatch(tab.DraftFile)) throw new ProjectValidationException("Path");
        return new ProjectStore().Open(System.IO.Path.Combine(DraftsDirectory, tab.DraftFile)).Data;
    }

    public void DeleteDraft(string draftId)
    {
        if (!DraftIdPattern.IsMatch(draftId) || !Directory.Exists(DraftsDirectory)) return;
        foreach (var path in Directory.EnumerateFiles(DraftsDirectory, "*-" + draftId[..8] + DraftExtension))
            TryDelete(path);
    }

    private static void WriteAtomic(string path, byte[] bytes)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally { TryDelete(temporary); }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }
}
