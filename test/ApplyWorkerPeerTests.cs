using System;
using System.Diagnostics;
using System.IO;
using NetworkProfileManager.Services;

namespace NetworkProfileManager.Tests;

// The UAC worker peer check must not depend on Process.MainModule: a medium-integrity
// parent cannot read modules of its elevated worker, which rejected every native apply.
public class ApplyWorkerPeerTests
{
    [Fact]
    public void ImagePathUsesLimitedQueryForTheCurrentProcess()
    {
        var expected = Environment.ProcessPath;
        Assert.False(string.IsNullOrEmpty(expected));
        Assert.Equal(Path.GetFullPath(expected!), ProjectApplyElevation.ImagePath(Environment.ProcessId), ignoreCase: true);
    }

    [Fact]
    public void SameExecutableMatchesOnlyTheExpectedImage()
    {
        int self = Environment.ProcessId;
        Assert.True(ProjectApplyElevation.SameExecutable(self, Environment.ProcessPath));
        Assert.True(ProjectApplyElevation.SameExecutable(self, Environment.ProcessPath!.ToUpperInvariant()));
        Assert.False(ProjectApplyElevation.SameExecutable(self, Path.Combine(Path.GetTempPath(), "NetworkProfileManager.exe")));
        Assert.False(ProjectApplyElevation.SameExecutable(self, null));
        Assert.False(ProjectApplyElevation.SameExecutable(self, ""));
    }

    [Fact]
    public void ExitedOrUnknownProcessIsNeverAccepted()
    {
        using var child = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/c exit 0")
            { UseShellExecute = false, CreateNoWindow = true })!;
        child.WaitForExit();
        int exitedId = child.Id;
        child.Dispose();
        // An exited PID may be reused, but never by this test host's image.
        Assert.False(ProjectApplyElevation.SameExecutable(exitedId, Environment.ProcessPath));
        Assert.Null(ProjectApplyElevation.ImagePath(0));
        Assert.False(ProjectApplyElevation.SameExecutable(0, Environment.ProcessPath));
    }
}
