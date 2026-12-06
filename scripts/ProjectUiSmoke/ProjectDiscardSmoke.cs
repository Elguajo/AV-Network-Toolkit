using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

internal static partial class Program
{
    private static void CheckProjectDiscard(string output)
    {
        foreach (var theme in new[] { "Dark", "Light" })
        foreach (var minimum in new[] { false, true })
        {
            ApplyRenderTheme(theme);
            var root = new ProjectWindow { Width = 700, Height = 540 };
            var vm = (ProjectViewModel)root.DataContext;
            try
            {
                root.Show(); Pump();
                if (!vm.CanDiscard()) throw new Exception("Clean project unexpectedly needs confirmation.");
                foreach (var action in new[] { "cancel", "enter", "escape", "close", "discard-enter", "discard" })
                {
                    vm.ProjectName = "Unsaved fixture";
                    WithDiscardPrompt(root, () => vm.NewCommand.Execute(null), dialog =>
                    {
                        if (dialog.Owner != root) throw new Exception("Project discard lost its owner.");
                        if (minimum) { dialog.Width = dialog.MinWidth; dialog.Height = dialog.MinHeight; Pump(); }
                        AssertDiscardSurface(dialog, theme);
                        if (action == "cancel") Capture(dialog, System.IO.Path.Combine(output, $"discard-{theme}-{(minimum ? "minimum" : "normal")}.png"));
                        switch (action)
                        {
                            case "cancel": ClickDiscardAction(dialog, "CancelButton"); break;
                            case "discard": ClickDiscardAction(dialog, "DiscardButton"); break;
                            case "discard-enter":
                                ((Wpf.Ui.Controls.Button)dialog.FindName("DiscardButton")).Focus();
                                DiscardKey(dialog, Key.Enter); break;
                            case "enter": DiscardKey(dialog, Key.Enter); break;
                            case "escape": DiscardKey(dialog, Key.Escape); break;
                            default: dialog.Close(); break;
                        }
                        if (dialog.IsVisible) throw new Exception($"{action} did not close the confirmation.");
                    });
                    if (action.StartsWith("discard", StringComparison.Ordinal))
                    {
                        // A newly created, not-yet-saved project is intentionally dirty.
                        if (vm.ProjectName != Loc.Get("Project.NewName") || vm.Profiles.Count != 0 || vm.Devices.Count != 0)
                            throw new Exception("Explicit discard did not reach New project.");
                    }
                    else if (!vm.HasUnsavedChanges || vm.ProjectName != "Unsaved fixture")
                        throw new Exception($"{action} discarded project changes.");
                }

                // A shared VM retains the root dialog service; the actual modal
                // editor must still own the confirmation, including at depth two.
                var parent = new Wpf.Ui.Controls.FluentWindow { Owner = root, Width = 700, Height = 540, ShowInTaskbar = false };
                parent.Show(); Pump();
                var device = new ProjectDeviceDialog(vm) { Owner = parent };
                CheckDiscardEditor(root, device, () => device.Draft.Name = "Detached device", () => device.ConfirmApplicationExit(),
                    () => device.Draft.Name == "Detached device" && vm.Devices.Count == 0);
                parent.Close();
            }
            finally { root.ApproveApplicationClose(); root.Close(); Pump(); }
            CheckInlineProfileDiscard(output, theme, minimum);
        }
    }

    // ADR-084: the profile editor sits inside the main window. Its confirmation belongs to that
    // window, and Cancel, Escape and a refused exit keep the detached draft and its focus.
    private static void CheckInlineProfileDiscard(string output, string theme, bool minimum)
    {
        var dialogs = new WindowDiscardDialogs();
        var project = new ProjectViewModel(dialogs, new FakeBrowser());
        AppPaths.OverrideDataDirectory(System.IO.Path.Combine(output, $"discard-profile-fixture-{theme}-{(minimum ? "minimum" : "normal")}"));
        var host = ShowProfileEditorHost(project, minimum); dialogs.Owner = host;
        try
        {
            ProfilesPanel(host).AddProfile(); SettleProfileEditor();
            var section = InlineProfileEditor(host);
            var draft = project.ProfileDraft ?? throw new Exception("Add did not open the in-page profile editor.");
            draft.Name = "Detached profile"; Pump();
            var field = BoundTextBox(section, nameof(ProjectProfileEditor.Name));
            field.Focus(); Pump();
            bool preserved() => ReferenceEquals(project.ProfileDraft, draft) && draft.Name == "Detached profile" && section.IsVisible && project.Profiles.Count == 0;
            bool approved = true;
            WithDiscardPrompt(host, () => approved = host.ConfirmApplicationExit(), dialog =>
            {
                if (dialog.Owner != host) throw new Exception("Confirmation must belong to the window that shows the in-page editor.");
                var original = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme().ToString();
                ApplyRenderTheme(original == "Dark" ? "Light" : "Dark"); Pump();
                AssertWindowTheme(dialog, original == "Dark" ? "Light" : "Dark");
                ApplyRenderTheme(original); Pump();
                ClickDiscardAction(dialog, "CancelButton");
            });
            if (approved || !preserved() || !field.IsKeyboardFocusWithin)
                throw new Exception("Cancel lost the detached profile draft, exit guard or editor focus.");
            var cancel = InlineProfileButton(host, "CancelDraft");
            WithDiscardPrompt(host, () => cancel.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)), dialog => DiscardKey(dialog, Key.Escape));
            if (!preserved()) throw new Exception("Escape allowed a dirty in-page editor to close.");
            WithDiscardPrompt(host, () => cancel.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)), dialog => ClickDiscardAction(dialog, "DiscardButton"));
            Pump();
            if (project.HasProfileDraft || section.IsVisible || project.Profiles.Count != 0)
                throw new Exception("Explicit discard did not close the in-page editor cleanly.");
        }
        finally { host.Close(); AppPaths.OverrideDataDirectory(null); Pump(); }
    }

    // Real Fluent discard prompt owned by the host window; every other project dialog is a safe fake.
    private sealed class WindowDiscardDialogs : IProjectDialogs
    {
        public Window? Owner;
        public string? OpenPath() => null;
        public string? ChooseFolder() => null;
        public string? SavePath(string? folder) => null;
        public bool ConfirmDiscard() => new ProjectDialogs(Owner ?? throw new InvalidOperationException("No host window.")).ConfirmDiscard();
        public bool ConfirmDelete() => false;
        public bool ConfirmDeleteDevice() => false;
        public bool ConfirmOpenDevice(string destination, bool isHttp, bool hostMismatch, bool unlinked) => false;
        public bool ConfirmOverwrite(string path) => false;
    }

    private static void CheckDiscardEditor(Window root, Window editor, Action dirty, Func<bool> canExit, Func<bool> preserved)
    {
        editor.Show(); editor.Activate(); Pump(); dirty();
        var field = Descendants(editor).OfType<TextBox>().First(t => t.IsVisible);
        field.Focus(); Pump();
        bool approved = true;
        WithDiscardPrompt(root, () => approved = canExit(), dialog =>
        {
            if (dialog.Owner != editor) throw new Exception("Confirmation must belong to the active nested editor.");
            var original = Wpf.Ui.Appearance.ApplicationThemeManager.GetAppTheme().ToString();
            ApplyRenderTheme(original == "Dark" ? "Light" : "Dark"); Pump();
            AssertWindowTheme(dialog, original == "Dark" ? "Light" : "Dark");
            ApplyRenderTheme(original); Pump();
            ClickDiscardAction(dialog, "CancelButton");
        });
        if (approved || !editor.IsVisible || !preserved() || !field.IsKeyboardFocusWithin)
            throw new Exception("Cancel lost the detached draft, exit guard or editor focus.");
        WithDiscardPrompt(root, editor.Close, dialog => DiscardKey(dialog, Key.Escape));
        if (!editor.IsVisible || !preserved()) throw new Exception("Escape allowed a dirty editor to close.");
        WithDiscardPrompt(root, editor.Close, dialog => ClickDiscardAction(dialog, "DiscardButton"));
        if (editor.IsVisible) throw new Exception("Explicit editor discard was rejected.");
        Pump();
        if (!preserved()) throw new Exception("Discarding a detached editor changed retained data.");
    }

    private static void AssertDiscardSurface(ProjectDiscardDialog dialog, string theme)
    {
        AssertWindowTheme(dialog, theme);
        var cancel = (Wpf.Ui.Controls.Button)dialog.FindName("CancelButton");
        var discard = (Wpf.Ui.Controls.Button)dialog.FindName("DiscardButton");
        if (!cancel.IsDefault || !cancel.IsCancel || discard.IsDefault || Keyboard.FocusedElement != cancel)
            throw new Exception("Discard must require a deliberate choice; focus/default/cancel must stay on Cancel.");
        if (AutomationProperties.GetName(cancel) != Loc.Get("Common.Cancel")
            || AutomationProperties.GetName(discard) != Loc.Get("Project.DiscardAction"))
            throw new Exception("Discard action accessible names are missing.");
        foreach (var button in new[] { cancel, discard })
        {
            var rect = button.TransformToAncestor(dialog).TransformBounds(new Rect(button.RenderSize));
            if (rect.Left < 0 || rect.Top < 0 || rect.Right > dialog.ActualWidth || rect.Bottom > dialog.ActualHeight)
                throw new Exception("Discard action is clipped.");
        }
        cancel.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous));
        if (Keyboard.FocusedElement != discard) throw new Exception("Discard is not keyboard reachable.");
        cancel.Focus();
    }

    private static void WithDiscardPrompt(Window root, Action trigger, Action<ProjectDiscardDialog> inspect)
    {
        Exception? failure = null;
        bool seen = false;
        root.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            var dialog = Application.Current.Windows.OfType<ProjectDiscardDialog>().SingleOrDefault(w => w.IsVisible);
            try
            {
                if (dialog == null) throw new Exception("The Fluent discard dialog did not open.");
                seen = true; Pump(); inspect(dialog);
            }
            catch (Exception e) { failure = e; }
            finally { if (dialog?.IsVisible == true) dialog.Close(); }
        }));
        trigger(); Pump();
        if (failure != null) throw new Exception("Discard confirmation failed.", failure);
        if (!seen) throw new Exception("Expected discard confirmation was bypassed.");
    }

    private static void ClickDiscardAction(ProjectDiscardDialog dialog, string name) =>
        ((Wpf.Ui.Controls.Button)dialog.FindName(name)).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static void DiscardKey(Window window, Key key)
    {
        var source = PresentationSource.FromVisual(window);
        InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyUpEvent });
        Pump();
    }
}
