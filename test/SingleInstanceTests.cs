using NetworkProfileManager.Helpers;

namespace NetworkProfileManager.Tests;

// AUD-01: a second ordinary launch must not run beside the first (it shared the data root
// and deleted the first copy's unsaved session drafts). Unique names keep these tests away
// from a real running application.
public sealed class SingleInstanceTests
{
    private static string UniqueName() => @"Local\AVNetworkToolkit_Test_" + Guid.NewGuid().ToString("N");

    [Fact]
    public void NameIsPerUserAndSeparatesDemoRuns()
    {
        var a = SingleInstance.NameFor("S-1-5-21-1-2-3-1001", demo: false);
        Assert.StartsWith(@"Local\AVNetworkToolkit_Instance_", a);
        Assert.Equal(a, SingleInstance.NameFor("S-1-5-21-1-2-3-1001", demo: false));
        Assert.NotEqual(a, SingleInstance.NameFor("S-1-5-21-1-2-3-1002", demo: false));
        Assert.Equal(a + "_Demo", SingleInstance.NameFor("S-1-5-21-1-2-3-1001", demo: true));
        Assert.DoesNotContain("1001", a); // the SID itself is not exposed in the object name
    }

    [Fact]
    public void SecondLaunchIsRefusedWhileTheFirstRunsAndAllowedAfterItExits()
    {
        var name = UniqueName();
        using (var first = SingleInstance.TryAcquire(name, showExisting: false))
        {
            Assert.NotNull(first);
            Assert.Null(SingleInstance.TryAcquire(name, showExisting: false));
            Assert.Null(SingleInstance.TryAcquire(name, showExisting: false));
        }
        using var next = SingleInstance.TryAcquire(name, showExisting: false);
        Assert.NotNull(next);
    }

    [Fact]
    public void SecondLaunchAsksTheRunningCopyToShowItsWindow()
    {
        var name = UniqueName();
        using var first = SingleInstance.TryAcquire(name, showExisting: false)!;
        using var shown = new SemaphoreSlim(0);
        first.Listen(() => shown.Release());

        Assert.Null(SingleInstance.TryAcquire(name, showExisting: true));
        Assert.True(shown.Wait(TimeSpan.FromSeconds(5)));
        Assert.Null(SingleInstance.TryAcquire(name, showExisting: true));
        Assert.True(shown.Wait(TimeSpan.FromSeconds(5))); // every later launch, not only the first
    }

    [Fact]
    public void MinimizedAutostartLeavesTheRunningWindowAlone()
    {
        var name = UniqueName();
        using var first = SingleInstance.TryAcquire(name, showExisting: false)!;
        using var shown = new SemaphoreSlim(0);
        first.Listen(() => shown.Release());

        Assert.Null(SingleInstance.TryAcquire(name, showExisting: false));
        Assert.False(shown.Wait(TimeSpan.FromMilliseconds(300)));
    }

    [Fact]
    public void ShowRequestBeforeListeningIsNotLost()
    {
        // A launch during the first copy's startup is answered once its window exists.
        var name = UniqueName();
        using var first = SingleInstance.TryAcquire(name, showExisting: false)!;
        Assert.Null(SingleInstance.TryAcquire(name, showExisting: true));
        using var shown = new SemaphoreSlim(0);
        first.Listen(() => shown.Release());
        Assert.True(shown.Wait(TimeSpan.FromSeconds(5)));
    }
}
