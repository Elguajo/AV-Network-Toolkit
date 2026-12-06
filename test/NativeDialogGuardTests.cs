using System.IO;
using System.Linq;
using Xunit;

namespace NetworkProfileManager.Tests;

/// <summary>
/// UI-DIALOGS-01: confirmations and notices use the Fluent ConfirmationDialog, not the
/// system MessageBox. The only allowed exception is the update handoff worker, a separate
/// process that runs on a background thread with no window or theme.
/// </summary>
public class NativeDialogGuardTests
{
    [Fact]
    public void ProductCodeUsesNoSystemMessageBoxOutsideTheUpdateWorker()
    {
        var dir = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AVNetworkToolkit.sln"))) dir = dir.Parent;
        var app = Path.Combine(dir?.FullName ?? throw new DirectoryNotFoundException("AVNetworkToolkit.sln not found"), "app");
        var sep = Path.DirectorySeparatorChar;
        var offenders = Directory.EnumerateFiles(app, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(sep + "obj" + sep) && !f.Contains(sep + "bin" + sep))
            .Where(f => File.ReadAllText(f).Contains("MessageBox.Show"))
            .Select(f => Path.GetRelativePath(app, f).Replace(sep, '/'))
            .ToArray();
        Assert.Equal(new[] { "Services/ApplicationUpdateHandoff.cs" }, offenders);
    }
}
