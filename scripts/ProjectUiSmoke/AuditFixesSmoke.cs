using System.IO;
using System.Windows;
using System.Windows.Controls;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

internal static partial class Program
{
    private static void RenderAuditFixes(string output)
    {
        foreach (var theme in new[] { "Dark", "Light" })
        foreach (var minimum in new[] { false, true })
        {
            ApplyRenderTheme(theme);
            var suffix = $"{theme}-{(minimum ? "minimum" : "normal")}";
            // ADR-084: the in-page profile editor keeps the draft and its actions when Keep is refused.
            var project = new ProjectViewModel(new FakeDialogs { Discard = true }, new FakeBrowser());
            var seed = new ProjectProfileEditor { Name = "Draft retained after a refused keep", Mode = "static", Address = "192.0.2.0", Prefix = "24" };
            AppPaths.OverrideDataDirectory(Path.Combine(output, "audit-fixture-" + suffix));
            var host = ShowProfileEditorHost(project, minimum);
            try
            {
                ProfilesPanel(host).AddProfile(seed); SettleProfileEditor();
                var section = InlineProfileEditor(host);
                var save = InlineProfileButton(host, "KeepDraft");
                ClickInlineProfileButton(host, "KeepDraft");
                if (!section.IsVisible || project.ProfileDraft?.Name != "Draft retained after a refused keep"
                    || InlineProfileError(host).Text.Length == 0 || project.Profiles.Count != 0)
                    throw new Exception("Refused keep lost the draft, closed the in-page editor or changed the project.");
                save.BringIntoView(); Pump();
                if (!save.IsEnabled) throw new Exception("Retry keep action is disabled.");
                AssertWorkspaceBounds(host, save);
                Capture(host, Path.Combine(output, $"profile-save-error-{suffix}.png"));
                ClickInlineProfileButton(host, "CancelDraft");
                if (section.IsVisible || project.HasProfileDraft || project.Profiles.Count != 0)
                    throw new Exception("Discarding the refused draft did not close the editor cleanly.");
            }
            finally { host.Close(); AppPaths.OverrideDataDirectory(null); Pump(); }

            var fixture = new ApplyFixture();
            var request = new ProjectApplyRequest(1, Guid.NewGuid(), DateTimeOffset.UtcNow.AddMinutes(1), fixture.Snapshot,
                new("dhcp", null, 0, null, "automatic", System.Collections.Immutable.ImmutableArray<string>.Empty));
            int offset = -1;
            var vm = new ProjectApplyViewModel(null, null, fixture, fixture, fixture,
                _ => Task.FromResult<IReadOnlyList<ApplyAdapterIdentity>>(new[] { fixture.Snapshot.Identity }),
                () => new[] { request }, fixture, readPage: page => { offset = page; return new[] { request }; },
                hasMore: () => offset == 0, unreadable: () => 2);
            var recovery = new ProjectApplyWindow(vm) { Width = minimum ? 620 : 760, Height = minimum ? 520 : 760 };
            recovery.Show(); Pump(); vm.ReadSnapshotsCommand.Execute(null); Pump();
            if (!vm.NextSnapshotsCommand.CanExecute(null) || !vm.Status.Contains(Loc.Format("Storage.UnreadableSnapshots", 2)))
                throw new Exception("Recovery pagination or corrupt-file warning missing.");
            Descendants(recovery).OfType<ScrollViewer>().First().ScrollToBottom(); Pump();
            Capture(recovery, Path.Combine(output, $"recovery-pagination-{suffix}.png"));
            vm.SelectedSnapshot = vm.Snapshots[0]; vm.NextSnapshotsCommand.Execute(null); Pump();
            if (offset != 1000 || vm.SelectedSnapshot != null || vm.NextSnapshotsCommand.CanExecute(null) || fixture.Executed != 0)
                throw new Exception("Recovery page retained a stale selection or executed a mutation.");
            recovery.Close(); Pump();
        }
    }
}
