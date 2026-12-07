using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NetworkProfileManager.Helpers;

namespace NetworkProfileManager.ViewModels;

/// <summary>One row of the Recent group in the Projects sidebar (ADR-087). Opening goes through the regular Open path.</summary>
public sealed record RecentProjectItem(string Path, string Name, string Caption, bool Exists)
{
    public string AccessibleName => Loc.Format("Projects.RecentOpen", Name);

    /// <summary>Recent paths (newest first) without the ones already open in the sidebar. A missing file stays listed.</summary>
    public static IReadOnlyList<RecentProjectItem> Build(IEnumerable<string> recent, IEnumerable<string?> openPaths, Func<string, bool> exists)
    {
        var open = openPaths.Where(p => !string.IsNullOrEmpty(p)).ToList();
        return recent
            .Where(path => !open.Any(o => ProjectTabsViewModel.SamePath(o, path)))
            .Select(path =>
            {
                var found = exists(path);
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (name.EndsWith(".avnet", StringComparison.OrdinalIgnoreCase)) name = name[..^".avnet".Length];
                if (string.IsNullOrWhiteSpace(name)) name = path;
                var folder = ShortFolder(System.IO.Path.GetDirectoryName(path) ?? path);
                return new RecentProjectItem(path, name, found ? folder : Loc.Format("Projects.RecentMissing", folder), found);
            })
            .ToList();
    }

    /// <summary>The end of the folder path is the useful part in a narrow list ("…\School\Gym"); the full path is the tooltip.</summary>
    internal static string ShortFolder(string folder)
    {
        var parts = folder.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length <= 3 ? folder : "…\\" + string.Join("\\", parts[^2..]);
    }
}
