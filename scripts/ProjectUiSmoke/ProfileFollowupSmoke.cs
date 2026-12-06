using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using NetworkProfileManager;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

internal static partial class Program
{
    private static void CheckProfileFollowup(string output)
    {
        foreach (var theme in new[] { "Dark", "Light" })
        foreach (var minimum in new[] { false, true })
        {
            ApplyRenderTheme(theme);
            var suffix = $"{theme}-{(minimum ? "minimum" : "normal")}";
            // ADR-084: the in-page profile editor attaches each unusable value to its own field.
            var editorProject = new ProjectViewModel(new FakeDialogs(), new FakeBrowser());
            AppPaths.OverrideDataDirectory(Path.Combine(output, "profile-fixture-" + suffix));
            var host = ShowProfileEditorHost(editorProject, minimum);
            try
            {
                foreach (var kind in new[] { "mask", "gateway", "secondary-only", "duplicate-dns", "network" })
                {
                    var seed = new ProjectProfileEditor { Name = "Equipment network", Mode = "static", Address = "192.0.2.20", Prefix = "24", DnsMode = "static", Dns1 = "192.0.2.53" };
                    ProfilesPanel(host).AddProfile(seed); SettleProfileEditor();
                    var vm = editorProject.ProfileDraft ?? throw new Exception("Seeded draft did not open the in-page editor.");
                    var section = InlineProfileEditor(host);
                    vm.ShowValidation();
                    var field = kind switch
                    {
                        "mask" => nameof(vm.Prefix), "gateway" => nameof(vm.Gateway),
                        "secondary-only" => nameof(vm.Dns1), "duplicate-dns" => nameof(vm.Dns2), _ => nameof(vm.Address)
                    };
                    switch (kind)
                    {
                        case "mask": vm.Prefix = "33"; break;
                        case "gateway": vm.Gateway = "198.51.100.1"; break;
                        case "secondary-only": vm.Dns1 = ""; vm.Dns2 = "192.0.2.54"; break;
                        case "duplicate-dns": vm.Dns2 = "192.0.2.53"; break;
                        default: vm.Address = "192.0.2.0"; break;
                    }
                    Pump();
                    var text = BoundTextBox(section, field);
                    if (vm.FirstInvalidField == null || !Validation.GetHasError(text) || vm[field].Length == 0)
                        throw new Exception("Profile error is not attached to its field: " + kind);
                    var save = InlineProfileButton(host, "KeepDraft");
                    save.BringIntoView(); Pump();
                    AssertWorkspaceBounds(host, save);
                    text.BringIntoView(); Pump();
                    AssertWorkspaceBounds(host, text);
                    Capture(host, Path.Combine(output, $"profile-field-{kind}-{suffix}.png"));
                    switch (kind)
                    {
                        case "mask": vm.Prefix = "24"; break;
                        case "gateway": vm.Gateway = "192.0.2.1"; break;
                        case "secondary-only": vm.Dns1 = "192.0.2.53"; break;
                        case "duplicate-dns": vm.Dns2 = "192.0.2.54"; break;
                        default: vm.Address = "192.0.2.20"; break;
                    }
                    Pump();
                    if (vm.FirstInvalidField != null || Validation.GetHasError(text)) throw new Exception("Corrected profile error did not clear: " + kind);
                    if (!editorProject.CancelProfileDraft() || editorProject.Profiles.Count != 0) throw new Exception("Cancelled field draft changed the project: " + kind);
                    Pump();
                }
            }
            finally { host.Close(); AppPaths.OverrideDataDirectory(null); Pump(); }

            AppPaths.OverrideDataDirectory(Path.Combine(output, "manual-fixture-" + suffix));
            MainViewModel? main = null; MainWindow? window = null;
            try
            {
                main = new MainViewModel(() => [new() { Id = "11111111-1111-4111-8111-111111111111", Name = "Ethernet fixture",
                    CurrentIp = "192.0.2.20", CurrentSubnet = "255.255.255.0", IsConnected = true }]);
                window = new MainWindow(main, new ProjectViewModel(new FakeDialogs(), new FakeBrowser()), (_, _, _) => throw new Exception("Unexpected apply"))
                { Width = minimum ? 760 : 1200, Height = minimum ? 520 : 850 };
                window.Show(); Pump();
                var expander = Descendants(window).OfType<Expander>().Single(e => e.Header?.ToString() == Loc.Get("Workspace.Manual"));
                expander.IsExpanded = true; Pump();
                var mask = BoundTextBox(window, "SelectedAdapter.EditSubnet");
                SetText(mask, "255.0.255.0");
                if (main.ApplyCommand.CanExecute(null) || !Validation.GetHasError(mask))
                    throw new Exception("Manual mask passed syntactic validation without the apply semantics.");
                SetText(mask, "255.255.255.0");
                var primary = BoundTextBox(window, "SelectedAdapter.EditPrimaryDns");
                var secondary = BoundTextBox(window, "SelectedAdapter.EditSecondaryDns");
                SetText(primary, "not-an-ip");
                if (main.ApplyCommand.CanExecute(null) || !Validation.GetHasError(primary)) throw new Exception("Manual DNS did not disable Apply or show its error.");
                var message = (TextBlock)window.FindName("ManualValidation");
                var applyButton = (Wpf.Ui.Controls.Button)window.FindName("ManualApply");
                applyButton.BringIntoView(); Pump();
                AssertWorkspaceBounds(window, applyButton);
                if (!message.IsVisible || message.Text != main.SelectedAdapter!.EditValidationMessage
                    || applyButton.Content?.ToString() != main.ApplyTargetLabel)
                    throw new Exception("Manual Apply lost its target or visible validation guidance.");
                Capture(window, Path.Combine(output, $"manual-invalid-dns-{suffix}.png"));
                SetText(primary, "192.0.2.53"); SetText(secondary, "192.0.2.53");
                if (main.ApplyCommand.CanExecute(null) || !Validation.GetHasError(secondary) || Validation.GetHasError(primary))
                    throw new Exception("Cross-field duplicate DNS validation is stale.");
                secondary.BringIntoView(); Pump();
                Capture(window, Path.Combine(output, $"manual-duplicate-dns-{suffix}.png"));
                SetText(primary, "");
                if (!Validation.GetHasError(primary)) throw new Exception("Secondary-only DNS has no primary field guidance.");
                Capture(window, Path.Combine(output, $"manual-secondary-only-{suffix}.png"));
                main.SelectedAdapter!.EditIsDhcp = true; Pump();
                if (!main.ApplyCommand.CanExecute(null) || Validation.GetHasError(primary) || Validation.GetHasError(secondary))
                    throw new Exception("DHCP retained disabled static DNS errors.");
                main.SelectedAdapter.EditIsDhcp = false; SetText(primary, "192.0.2.54");
                if (!main.ApplyCommand.CanExecute(null) || Validation.GetHasError(primary) || Validation.GetHasError(secondary))
                    throw new Exception("Corrected manual DNS did not restore Apply.");
                CheckManualIpv4Input(window, main);
                CheckSaveManualDraft(window, main);
                Capture(window, Path.Combine(output, $"manual-ipv4-entry-{suffix}.png"));
            }
            finally { window?.Close(); main?.Diagnostics.Dispose(); AppPaths.OverrideDataDirectory(null); Pump(); }

            var f = new ApplyFixture { Consent = true, Fail = false, FinishFails = true };
            var profile = new ProjectProfile { Name = "Equipment network", Mode = "static", Ipv4 = new()
                { Address = "192.0.2.20", PrefixLength = 24, Dns = new() { Mode = "leave-unchanged" } } };
            var vmRecovery = new ProjectApplyViewModel(profile, null, f, f, f,
                _ => Task.FromResult<IReadOnlyList<ApplyAdapterIdentity>>([f.Snapshot.Identity]),
                () => Array.Empty<ProjectApplyRequest>(), f, verificationAttempts: 1);
            var recovery = new ProjectApplyWindow(vmRecovery) { Width = minimum ? 620 : 760, Height = minimum ? 520 : 760 };
            try
            {
                recovery.Show(); Pump(); vmRecovery.RefreshAsync().GetAwaiter().GetResult(); vmRecovery.SelectedAdapter = vmRecovery.Adapters.Single();
                vmRecovery.ReviewAsync(false).GetAwaiter().GetResult(); vmRecovery.ApplyAsync().GetAwaiter().GetResult();
                vmRecovery.ReviewAsync(true).GetAwaiter().GetResult(); vmRecovery.ApplyAsync().GetAwaiter().GetResult(); Pump();
                var feedback = (TextBlock)recovery.View.FindName("ApplyFeedback");
                if (!feedback.Text.Contains(Loc.Get("Apply.Recovered")) || !feedback.Text.Contains(Loc.Get("Apply.JournalWarning")) || f.Opened != 0)
                    throw new Exception("Verified recovery lost final journal warning or opened a browser.");
                AssertDialogActionVisible(recovery, feedback);
                Capture(recovery, Path.Combine(output, $"recovery-journal-warning-{suffix}.png"));
            }
            finally { recovery.Close(); Pump(); }
        }
    }

    private static void CheckSaveManualDraft(MainWindow window, MainViewModel main)
    {
        // ADR-081: "Save as profile" opens the project profile editor seeded from the manual fields.
        var adapter = main.SelectedAdapter!;
        int profiles = window.Project.Profiles.Count;
        var button = Descendants(window).OfType<Wpf.Ui.Controls.Button>().Single(b => b.Content?.ToString() == Loc.Get("Uxs.SaveDraft"));
        DeviceClick(button); Pump();
        // The seeded profile opens in the in-page editor, not in a window.
        var draft = window.Project.ProfileDraft ?? throw new Exception("Save draft did not open the in-page profile editor.");
        var prefix = IpFormat.PrefixLength(adapter.EditSubnet)?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "";
        if (!window.Project.ProfileDraftIsNew
            || draft.IsStatic == adapter.EditIsDhcp || adapter.EditIsStatic && (draft.Address != adapter.EditIp || draft.Prefix != prefix
            || draft.Gateway != adapter.EditGateway || draft.Dns1 != adapter.EditPrimaryDns || draft.Dns2 != adapter.EditSecondaryDns))
            throw new Exception("Save draft did not copy the manual adapter fields.");
        if (!window.Project.CancelProfileDraft() || window.Project.Profiles.Count != profiles) throw new Exception("Manual draft save/cancel failed.");
    }

    private static void CheckManualIpv4Input(MainWindow window, MainViewModel main)
    {
        foreach (var (field, typed, expected) in new[]
        {
            ("EditIp", "1920.2.100", "192.0.2.100"),
            ("EditSubnet", "2552552550", "255.255.255.0"),
            ("EditGateway", "1920.2.1", "192.0.2.1"),
            ("EditPrimaryDns", "1920.2.53", "192.0.2.53"),
            ("EditSecondaryDns", "19851.10054", "198.51.100.54")
        })
        {
            var text = BoundTextBox(window, "SelectedAdapter." + field);
            text.BringIntoView(); text.Focus(); Pump();
            SetText(text, "");
            foreach (char character in typed) ComposeText(text, character.ToString());
            if (text.Text != expected || text.CaretIndex != expected.Length || Validation.GetHasError(text))
                throw new Exception($"Manual IPv4 entry in {field} produced '{text.Text}' at {text.CaretIndex} instead of '{expected}'.");
        }
        if (!main.ApplyCommand.CanExecute(null)) throw new Exception("Formatted IPv4 drafts did not enable Apply.");

        var ip = BoundTextBox(window, "SelectedAdapter.EditIp");
        ip.BringIntoView(); ip.Focus(); Pump();
        ip.Select(8, 3);
        ComposeText(ip, "20");
        ip.Select(4, 1);
        ComposeText(ip, "1");
        if (ip.Text != "192.1.2.20") throw new Exception("Selection or middle edit was changed by IPv4 formatting.");

        SetText(ip, "192");
        ip.CaretIndex = 3;
        ComposeText(ip, "0");
        DiscardKey(window, Key.Back);
        if (ip.Text != "192." || ip.CaretIndex != 4) throw new Exception("Backspace lost the caret or altered the IPv4 draft.");
        DiscardKey(window, Key.Back);
        ComposeText(ip, "0.2.20");
        if (ip.Text != "1920.2.20" || !Validation.GetHasError(ip) || main.ApplyCommand.CanExecute(null))
            throw new Exception("Multi-character composition was formatted or invalid IPv4 enabled Apply.");

        SetText(ip, "999");
        ip.CaretIndex = 3;
        ComposeText(ip, "1");
        if (ip.Text != "9991" || main.ApplyCommand.CanExecute(null))
            throw new Exception("Invalid IPv4 prefix was reformatted or enabled Apply.");

        SetText(ip, "");
        ComposeText(ip, "192.0.2.20");
        if (main.SelectedAdapter!.EditIp != ip.Text || !main.ApplyCommand.CanExecute(null))
            throw new Exception("Complete IPv4 text did not reach the existing binding.");

        SetText(ip, "192");
        ip.CaretIndex = 3;
        ComposeText(ip, "0");
        ip.Undo();
        if (ip.Text != "192") throw new Exception("Undo did not remove the automatic dot together with its digit.");
        foreach (char character in ".0.2.20") ComposeText(ip, character.ToString());
        if (ip.Text != "192.0.2.20" || !main.ApplyCommand.CanExecute(null))
            throw new Exception("An explicit dot after a three-digit octet did not work.");
    }

    private static void ComposeText(System.Windows.Controls.TextBox text, string input) =>
        TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, text, input));

    private static System.Windows.Controls.TextBox BoundTextBox(DependencyObject root, string path) =>
        Descendants(root).OfType<System.Windows.Controls.TextBox>().Single(t =>
            BindingOperations.GetBinding(t, System.Windows.Controls.TextBox.TextProperty)?.Path.Path == path);

    private static void SetText(System.Windows.Controls.TextBox text, string value)
    { text.Text = value; text.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)!.UpdateSource(); Pump(); }
}
