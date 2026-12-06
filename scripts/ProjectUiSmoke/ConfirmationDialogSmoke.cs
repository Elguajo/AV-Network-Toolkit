using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;
using NetworkProfileManager.Views;

// UI-DIALOGS-01: every former system MessageBox now uses the Fluent ConfirmationDialog.
internal static partial class Program
{
    private static void CheckConfirmationDialogs(string output)
    {
        foreach (var theme in new[] { "Dark", "Light" })
        foreach (var minimum in new[] { false, true })
        {
            ApplyRenderTheme(theme);
            var size = minimum ? "minimum" : "normal";
            var root = new ProjectWindow { Width = 700, Height = 540 };
            var vm = (ProjectViewModel)root.DataContext;
            try
            {
                root.Show(); Pump();
                // Profile delete through the real ProjectDialogs boundary: only the explicit
                // "Delete profile" action removes it; Cancel, Enter on open, Escape and close keep it.
                foreach (var action in new[] { "cancel", "enter", "escape", "close", "confirm-enter", "confirm" })
                {
                    var profile = new ProjectProfile { Name = "Delete fixture", Mode = "dhcp" };
                    vm.Profiles.Add(profile);
                    vm.SelectedProfile = profile; Pump();
                    WithConfirmation(root, () => vm.DeleteProfileCommand.Execute(null), dialog =>
                    {
                        if (dialog.Owner != root) throw new Exception("Profile delete confirmation lost its owner.");
                        if (minimum) { dialog.Width = dialog.MinWidth; dialog.Height = dialog.MinHeight; Pump(); }
                        AssertConfirmationSurface(dialog, theme, Loc.Get("Confirm.DeleteProfile"));
                        if (((TextBlock)dialog.FindName("Heading")).Text != Loc.Get("Project.DeleteConfirm"))
                            throw new Exception("Profile delete confirmation lost its question.");
                        if (action == "cancel") Capture(dialog, System.IO.Path.Combine(output, $"delete-profile-{theme}-{size}.png"));
                        ConfirmationAction(dialog, action);
                    });
                    bool removed = !vm.Profiles.Contains(profile);
                    if (action.StartsWith("confirm", StringComparison.Ordinal) != removed)
                        throw new Exception($"Profile delete {action}: removed={removed}.");
                    if (!removed) vm.Profiles.Remove(profile);
                }

                // Long text: the open-device warning and a detailed apply review stay readable,
                // scroll inside the body and keep both actions visible.
                var dialogs = new ProjectDialogs(root);
                CheckLongConfirmation(root, output, $"open-device-{theme}-{size}", minimum, theme, Loc.Get("Confirm.OpenInBrowser"),
                    () => dialogs.ConfirmOpenDevice("http://192.0.2.44:8080/admin", true, true, true));
                var review = string.Join("\n", Enumerable.Range(1, 40).Select(i => $"Line {i}: IPv4 192.0.2.{i} → 198.51.100.{i}"));
                CheckLongConfirmation(root, output, $"apply-review-{theme}-{size}", minimum, theme, Loc.Get("Common.Apply"),
                    () => ConfirmationDialog.Confirm(root, Loc.Get("Apply.Title"), Loc.Get("Confirm.ApplyHeading"), review, Loc.Get("Common.Apply")));

                // A notice has one Close button that is default, cancel and focused.
                WithConfirmation(root, () => ConfirmationDialog.Inform(root, Loc.Get("Apply.Title"), Loc.Get("Confirm.CannotStart"), Loc.Get("Apply.Unsupported")), dialog =>
                {
                    if (minimum) { dialog.Width = dialog.MinWidth; dialog.Height = dialog.MinHeight; Pump(); }
                    var confirm = (Wpf.Ui.Controls.Button)dialog.FindName("ConfirmButton");
                    var close = (Wpf.Ui.Controls.Button)dialog.FindName("CancelButton");
                    AssertWindowTheme(dialog, theme);
                    if (confirm.IsVisible || !close.IsDefault || !close.IsCancel || Keyboard.FocusedElement != close
                        || AutomationProperties.GetName(close) != Loc.Get("Common.Close"))
                        throw new Exception("Notice must offer a single focused Close button.");
                    AssertInside(dialog, close);
                    Capture(dialog, System.IO.Path.Combine(output, $"notice-{theme}-{size}.png"));
                    ConfirmationKey(dialog, Key.Enter);
                });
            }
            finally { root.ApproveApplicationClose(); root.Close(); Pump(); }
        }
    }

    private static void CheckLongConfirmation(Window root, string output, string name, bool minimum, string theme, string verb, Func<bool> show)
    {
        foreach (var action in new[] { "enter", "confirm" })
        {
            bool result = false;
            WithConfirmation(root, () => result = show(), dialog =>
            {
                if (minimum) { dialog.Width = dialog.MinWidth; dialog.Height = dialog.MinHeight; Pump(); }
                if (!minimum && dialog.ActualHeight <= 260) throw new Exception($"{name}: long text did not grow the dialog.");
                if (dialog.ActualHeight > SystemParameters.WorkArea.Height * 0.75 + 1) throw new Exception($"{name}: dialog exceeds the work area cap.");
                AssertConfirmationSurface(dialog, theme, verb);
                var body = (TextBlock)dialog.FindName("Body");
                if (body.Visibility != Visibility.Visible || body.TextWrapping != TextWrapping.Wrap) throw new Exception($"{name}: body text hidden or unwrapped.");
                if (action == "enter") Capture(dialog, System.IO.Path.Combine(output, name + ".png"));
                ConfirmationAction(dialog, action);
            });
            if (result != (action == "confirm")) throw new Exception($"{name} {action}: result {result}.");
        }
    }

    private static void AssertConfirmationSurface(ConfirmationDialog dialog, string theme, string verb)
    {
        AssertWindowTheme(dialog, theme);
        var cancel = (Wpf.Ui.Controls.Button)dialog.FindName("CancelButton");
        var confirm = (Wpf.Ui.Controls.Button)dialog.FindName("ConfirmButton");
        if (!cancel.IsDefault || !cancel.IsCancel || confirm.IsDefault || confirm.IsCancel || Keyboard.FocusedElement != cancel)
            throw new Exception("Confirmation must require a deliberate choice; focus/default/cancel must stay on Cancel.");
        if (AutomationProperties.GetName(cancel) != Loc.Get("Common.Cancel") || AutomationProperties.GetName(confirm) != verb
            || (string)confirm.Content != verb)
            throw new Exception($"Confirmation action names are wrong (expected '{verb}').");
        if (cancel.Appearance != Wpf.Ui.Controls.ControlAppearance.Primary) throw new Exception("Cancel is not the primary action.");
        AssertInside(dialog, cancel); AssertInside(dialog, confirm);
        cancel.MoveFocus(new TraversalRequest(FocusNavigationDirection.Previous));
        if (Keyboard.FocusedElement != confirm) throw new Exception("The confirm action is not keyboard reachable.");
        cancel.Focus(); Pump();
    }

    private static void AssertInside(Window dialog, FrameworkElement element)
    {
        var rect = element.TransformToAncestor(dialog).TransformBounds(new Rect(element.RenderSize));
        if (rect.Left < 0 || rect.Top < 0 || rect.Right > dialog.ActualWidth || rect.Bottom > dialog.ActualHeight)
            throw new Exception("Confirmation action is clipped.");
    }

    private static void ConfirmationAction(ConfirmationDialog dialog, string action)
    {
        switch (action)
        {
            case "cancel": Click((Wpf.Ui.Controls.Button)dialog.FindName("CancelButton")); break;
            case "confirm": Click((Wpf.Ui.Controls.Button)dialog.FindName("ConfirmButton")); break;
            case "confirm-enter":
                ((Wpf.Ui.Controls.Button)dialog.FindName("ConfirmButton")).Focus();
                ConfirmationKey(dialog, Key.Enter); break;
            case "enter": ConfirmationKey(dialog, Key.Enter); break;
            case "escape": ConfirmationKey(dialog, Key.Escape); break;
            default: dialog.Close(); break;
        }
        if (dialog.IsVisible) throw new Exception($"{action} did not close the confirmation.");

        static void Click(Wpf.Ui.Controls.Button button) =>
            button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
    }

    private static void ConfirmationKey(Window window, Key key)
    {
        var source = PresentationSource.FromVisual(window);
        InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyDownEvent });
        InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, key) { RoutedEvent = Keyboard.KeyUpEvent });
        Pump();
    }

    private static void WithConfirmation(Window root, Action trigger, Action<ConfirmationDialog> inspect)
    {
        Exception? failure = null;
        bool seen = false;
        root.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            var dialog = Application.Current.Windows.OfType<ConfirmationDialog>().SingleOrDefault(w => w.IsVisible);
            try
            {
                if (dialog == null) throw new Exception("The Fluent confirmation did not open.");
                seen = true; Pump(); inspect(dialog);
            }
            catch (Exception e) { failure = e; }
            finally { if (dialog?.IsVisible == true) dialog.Close(); }
        }));
        trigger(); Pump();
        if (failure != null) throw new Exception("Fluent confirmation check failed.", failure);
        if (!seen) throw new Exception("Expected confirmation was bypassed.");
    }
}
