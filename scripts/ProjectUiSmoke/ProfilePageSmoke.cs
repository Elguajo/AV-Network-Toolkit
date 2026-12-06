using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

internal static partial class Program
{
    // ADR-085 / UI-PROFILE-PAGE-02: History and recovery is a "Last change" line under the adapter facts, and
    // "History (N)" opens the full log in the Fluent dialog host. No restore, apply or network traffic is run here:
    // restore is only checked for its target, Clear history is cancelled at its confirmation.
    private static void CheckProfilePage(string output)
    {
        foreach (var theme in new[] { "Light", "Dark" })
        foreach (var minimum in new[] { false, true })
        {
            ApplyRenderTheme(theme);
            var suffix = theme + (minimum ? "-minimum" : "-normal");
            var root = Path.Combine(output, "profile-page-" + suffix + "-" + Guid.NewGuid());
            AppPaths.OverrideDataDirectory(root);
            try { RenderProfilePage(output, suffix, minimum); RenderApplyOnce(output, suffix, minimum); }
            finally { AppPaths.OverrideDataDirectory(null); }
        }
    }

    private static void RenderProfilePage(string output, string suffix, bool minimum)
    {
        const string changedId = "33333333-3333-4333-8333-333333333333", cleanId = "44444444-4444-4444-8444-444444444444";
        var history = new HistoryRepository();
        var now = new DateTime(2026, 12, 7, 14, 2, 0);
        history.Append(changedId, new() { Timestamp = now.AddDays(-4), AdapterId = changedId, AdapterName = "Ethernet fixture",
            OldIp = "198.51.100.100", NewIp = "DHCP", IsDhcp = true });
        history.Append(changedId, new() { Timestamp = now.AddHours(-3), AdapterId = changedId, AdapterName = "Ethernet fixture",
            OldIp = "", WasDhcp = true, NewIp = "203.0.113.100", ProfileName = "DSP / Dante", RecoveryOperationId = Guid.NewGuid() });
        history.Append(changedId, new() { Timestamp = now, AdapterId = changedId, AdapterName = "Ethernet fixture",
            OldIp = "203.0.113.100", OldSubnet = "255.255.255.0", NewIp = "192.0.2.50", ProfileName = "Crestron Control",
            RecoveryOperationId = Guid.NewGuid() });
        var adapters = new List<AdapterInfo>
        {
            new() { Id = changedId, Name = "Ethernet fixture", AdapterType = "Ethernet", IsConnected = true,
                CurrentIp = "192.0.2.50", CurrentSubnet = "255.255.255.0", CurrentPrimaryDns = "198.51.100.53" },
            new() { Id = cleanId, Name = "USB Ethernet fixture", AdapterType = "Ethernet", IsConnected = true,
                CurrentIp = "198.51.100.25", CurrentSubnet = "255.255.255.0", IsDhcp = true }
        };
        var fake = new DiagnosticsSurface { Gate = null };
        var main = new MainViewModel(() => adapters.ToList(), new AdapterDiagnosticsViewModel(fake, new(fake)));
        var window = new MainWindow(main, new ProjectViewModel(new FakeDialogs(), new FakeBrowser()))
            { Width = minimum ? 760 : 1200, Height = minimum ? 520 : 850 };
        window.Show(); Pump();
        try
        {
            WaitFor(() => main.SelectedAdapter != null && !main.IsLoading, "Adapter fixture did not load.");
            main.SelectedAdapter = main.Adapters.Single(a => a.Info.Id == changedId); Pump();
            var adapter = main.SelectedAdapter!;
            if (Descendants(window).OfType<Expander>().Any(e => e.Header?.ToString() == Loc.Get("Workspace.History"))
                || Descendants(window).OfType<HistoryPanel>().Any())
                throw new Exception("The profile page still shows the History and recovery section.");

            var row = (FrameworkElement)window.FindName("LastChangeRow");
            var text = (TextBlock)window.FindName("LastChangeText");
            var restore = (Wpf.Ui.Controls.Button)window.FindName("ReviewRestoreLast");
            var open = (Wpf.Ui.Controls.Button)window.FindName("OpenHistory");
            string expected = Loc.Format("History.LastChangeProfile", now, "203.0.113.100", "192.0.2.50", "Crestron Control");
            if (!row.IsVisible || text.Text != expected || adapter.History.Count != 3)
                throw new Exception($"Last change line is wrong: '{text.Text}'.");
            if (!ReferenceEquals(restore.CommandParameter, adapter.History[0]) || restore.Command != main.RevertCommand
                || !restore.Command.CanExecute(restore.CommandParameter) || AutomationProperties.GetName(restore) != Loc.Get("History.ReviewRestore"))
                throw new Exception("Review restore does not target the newest change through the existing review.");
            if (open.Content?.ToString() != Loc.Format("History.Open", 3) || AutomationProperties.GetName(open) != Loc.Format("History.Open", 3))
                throw new Exception("History button does not name the entry count.");
            foreach (var control in new FrameworkElement[] { restore, open })
            {
                var bounds = control.TransformToAncestor(window).TransformBounds(new Rect(control.RenderSize));
                if (bounds.Right > window.ActualWidth || bounds.Left < 0) throw new Exception("Last change action is clipped.");
            }
            Capture(window, Path.Combine(output, $"profile-page-last-change-{suffix}.png"));

            // History (3): the full log in the dialog host.
            var host = (Wpf.Ui.Controls.ContentDialogHost)window.FindName("RootDialogHost");
            open.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            WaitFor(() => window.HistoryDialog is { IsLoaded: true }, "History dialog did not open.");
            var dialog = window.HistoryDialog!;
            var panel = Descendants(dialog).OfType<HistoryPanel>().Single();
            var model = (HistoryDialogModel)panel.DataContext;
            if (dialog.Title?.ToString() != Loc.Format("History.DialogTitle", "Ethernet fixture")
                || dialog.SecondaryButtonText != Loc.Get("History.RecoveryButton") || model.SelectedAdapter != adapter
                || Descendants(panel).OfType<ContentPresenter>().Count(p => p.Content is HistoryEntry) != 3)
                throw new Exception("History dialog does not list the adapter's three changes with Network recovery.");
            var legacy = Descendants(panel).OfType<TextBlock>().Count(t => t.IsVisible && t.Text == Loc.Get("Uxs.LegacyHistory"));
            if (legacy != 1) throw new Exception("History dialog did not mark exactly one legacy entry.");
            Capture(window, Path.Combine(output, $"profile-page-history-{suffix}.png"));

            // Details: the history dialog closes first, then the details dialog opens.
            model.DetailsCommand.Execute(adapter.History[0]);
            WaitFor(() => window.HistoryDialog == null && host.Content is Wpf.Ui.Controls.ContentDialog { IsLoaded: true } details
                && Equals(details.Title, Loc.Get("Uxs.HistoryDetails")), "Details did not replace the history dialog.");
            ((Wpf.Ui.Controls.ContentDialog)host.Content!).Hide(Wpf.Ui.Controls.ContentDialogResult.None);
            WaitFor(() => host.Content == null, "Details dialog did not close.");

            // Clear history: the dialog closes, then the existing confirmation asks; Cancel keeps every entry.
            open.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            WaitFor(() => window.HistoryDialog is { IsLoaded: true }, "History dialog did not reopen.");
            model = (HistoryDialogModel)Descendants(window.HistoryDialog!).OfType<HistoryPanel>().Single().DataContext;
            model.ClearHistoryCommand.Execute(null);
            WaitFor(() => window.HistoryDialog == null && host.Content is Wpf.Ui.Controls.ContentDialog { IsLoaded: true } confirm
                && Equals(confirm.Title, Loc.Get("Confirm.ClearHistoryTitle")), "Clear history did not ask first.");
            Capture(window, Path.Combine(output, $"profile-page-clear-confirm-{suffix}.png"));
            ((Wpf.Ui.Controls.ContentDialog)host.Content!).Hide(Wpf.Ui.Controls.ContentDialogResult.None);
            WaitFor(() => host.Content == null, "Clear history confirmation did not close.");
            if (adapter.History.Count != 3 || new HistoryRepository().Load(changedId).Count != 3)
                throw new Exception("Cancelled Clear history removed entries.");

            // Close keeps everything and starts nothing.
            open.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            WaitFor(() => window.HistoryDialog is { IsLoaded: true }, "History dialog did not open a third time.");
            window.HistoryDialog!.Hide(Wpf.Ui.Controls.ContentDialogResult.None);
            WaitFor(() => window.HistoryDialog == null && host.Content == null, "History dialog did not close.");
            if (window.OwnedWindows.Count != 0 || fake.Sends != 0) throw new Exception("Closing history opened a window or sent traffic.");

            // An adapter the app never changed has no Last change line.
            main.SelectedAdapter = main.Adapters.Single(a => a.Info.Id == cleanId); Pump();
            if (row.IsVisible || main.SelectedAdapter!.HasHistory) throw new Exception("Last change line shown for an unchanged adapter.");
            Capture(window, Path.Combine(output, $"profile-page-no-history-{suffix}.png"));
        }
        finally { window.Close(); Pump(); }
    }

    // ADR-085 step 3: no Manual network settings; the profile editor applies once through the usual review
    // (fake apply surface, nothing reaches Windows) and keeps no profile.
    private static void RenderApplyOnce(string output, string suffix, bool minimum)
    {
        var f = new ApplyFixture { Fail = false };
        f.Snapshot = f.Snapshot with { Dad = new(3, true) };
        var service = new LocalProfileApplyService(f, f,
            _ => Task.FromResult<IReadOnlyList<ApplyAdapterIdentity>>(new[] { f.Snapshot.Identity }), _ => throw new Exception(), 1);
        string alias = f.Snapshot.Identity.Alias;
        var main = new MainViewModel(() => new() { new() { Id = f.Snapshot.Identity.Id.ToString(), Name = alias,
            CurrentIp = "192.0.2.10", CurrentSubnet = "255.255.255.0", IsConnected = true } }, apply: service);
        var window = new MainWindow(main, new ProjectViewModel(new FakeDialogs(), new FakeBrowser()), (_, _, _) => { })
            { Width = minimum ? 760 : 1200, Height = minimum ? 520 : 850 };
        window.Show(); Pump();
        try
        {
            WaitFor(() => main.SelectedAdapter != null && !main.IsLoading, "Apply fixture adapter did not load.");
            if (window.FindName("ManualApply") != null || window.FindName("ManualValidation") != null)
                throw new Exception("The profile page still shows Manual network settings.");
            window.AddProjectProfile(); SettleProfileEditor();
            var project = window.Project;
            var draft = project.ProfileDraft ?? throw new Exception("Add profile did not open the editor.");
            var once = InlineProfileButton(window, "ApplyOnceDraft");
            var paste = InlineProfileButton(window, "PasteCidr");
            if (once.Content?.ToString() != Loc.Format("Profiles.ApplyOnceTo", alias) || !once.IsEnabled || !once.IsVisible
                || AutomationProperties.GetName(once) != Loc.Format("Profiles.ApplyOnceTo", alias) || !paste.IsVisible)
                throw new Exception("Editor lacks a named Apply once or Paste IP and prefix.");
            foreach (var control in new FrameworkElement[] { once, InlineProfileButton(window, "KeepDraft"), InlineProfileButton(window, "CancelDraft"), paste })
            { control.BringIntoView(); Pump(); AssertWorkspaceBounds(window, control); }
            InlineProfileEditor(window).BringIntoView(); Pump();
            Capture(window, Path.Combine(output, $"profile-editor-{suffix}.png"));

            // Invalid values: no review opens and the error stays in the form.
            draft.IsStatic = true; draft.Address = "192.0.2.0"; draft.Prefix = "24"; Pump();
            once.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Pump();
            if (Descendants(window).OfType<Wpf.Ui.Controls.ContentDialog>().Any(d => d.IsVisible) || f.Executed != 0
                || string.IsNullOrEmpty(InlineProfileError(window).Text) || main.IsLoading)
                throw new Exception("Apply once started with invalid values or hid the error.");
            once.BringIntoView(); Pump();
            Capture(window, Path.Combine(output, $"profile-editor-invalid-{suffix}.png"));

            // Valid values and no name: the usual review opens; Cancel keeps the editor and changes nothing.
            draft.Address = "192.0.2.20"; Pump();
            var review = OpenApplyOnceReview(window, once);
            Capture(window, Path.Combine(output, $"profile-editor-review-{suffix}.png"));
            DeviceClick(Descendants(review).OfType<Wpf.Ui.Controls.Button>().Single(b => b.IsVisible && b.Content?.ToString() == Loc.Get("Common.Cancel")));
            WaitFor(() => !main.IsLoading && !review.IsVisible, "Cancelled Apply once did not finish.");
            if (!ReferenceEquals(project.ProfileDraft, draft) || f.Executed != 0 || project.Profiles.Count != 0 || main.SelectedAdapter!.HasHistory)
                throw new Exception("Cancelled Apply once closed the editor, applied or kept a profile.");

            // Apply: the editor closes, nothing is kept, and the history names the manual settings.
            review = OpenApplyOnceReview(window, once);
            DeviceClick(Descendants(review).OfType<Wpf.Ui.Controls.Button>().Single(b => b.IsVisible && b.Content?.ToString() == Loc.Get("Common.Apply")));
            WaitFor(() => !main.IsLoading && !project.HasProfileDraft, "Completed Apply once did not close the editor.");
            if (f.Executed != 1 || project.Profiles.Count != 0 || project.HasUnsavedChanges
                || main.SelectedAdapter!.LastChange?.ProfileName != Loc.Get("Profiles.ApplyOnceName"))
                throw new Exception("Apply once did not apply exactly once without keeping a profile.");
            Capture(window, Path.Combine(output, $"profile-editor-applied-{suffix}.png"));
        }
        finally { window.Close(); main.Diagnostics.Dispose(); Pump(); }
    }

    private static Wpf.Ui.Controls.ContentDialog OpenApplyOnceReview(MainWindow window, Wpf.Ui.Controls.Button once)
    {
        once.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        WaitFor(() => Descendants(window).OfType<Wpf.Ui.Controls.ContentDialog>().Any(d => d.IsVisible && d.Content is ApplyConfirmationContent),
            "Apply once did not open the apply review.");
        return Descendants(window).OfType<Wpf.Ui.Controls.ContentDialog>().Single(d => d.IsVisible);
    }

    private static void WaitFor(Func<bool> condition, string failure)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition() && DateTime.UtcNow < deadline) { Pump(); Thread.Sleep(5); }
        if (!condition()) throw new Exception(failure);
        Pump();
    }
}
