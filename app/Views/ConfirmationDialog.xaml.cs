using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using NetworkProfileManager.Helpers;

namespace NetworkProfileManager.Views;

/// <summary>
/// Owner-centred Fluent/Mica confirmation or notice (UI-DIALOGS-01). It replaces the system
/// MessageBox and reuses the UI-DISCARD-01 surface: an explicit action verb, and Cancel (or
/// Close for a notice) as the primary, default and cancel button with initial focus, so Enter
/// on opening, Escape and the title-bar close all refuse.
/// </summary>
public partial class ConfirmationDialog : Wpf.Ui.Controls.FluentWindow
{
    internal ConfirmationDialog(string title, string heading, string? body, string? confirmText, string cancelText)
    {
        InitializeComponent();
        Title = title;
        DialogTitleBar.Title = title;
        Heading.Text = heading;
        Body.Text = body ?? "";
        if (string.IsNullOrEmpty(body)) Body.Visibility = Visibility.Collapsed;
        if (confirmText == null) ConfirmButton.Visibility = Visibility.Collapsed;
        else { ConfirmButton.Content = confirmText; AutomationProperties.SetName(ConfirmButton, confirmText); }
        CancelButton.Content = cancelText;
        AutomationProperties.SetName(CancelButton, cancelText);
        Loaded += (_, _) => CancelButton.Focus();
    }

    /// <summary>Asks before an action. Returns true only when the explicit action is invoked.</summary>
    internal static bool Confirm(Window? owner, string title, string heading, string? body, string confirmText) =>
        Present(new ConfirmationDialog(title, heading, body, confirmText, Loc.Get("Common.Cancel")), owner);

    /// <summary>Shows a notice with a single Close button.</summary>
    internal static void Inform(Window? owner, string title, string heading, string? body) =>
        Present(new ConfirmationDialog(title, heading, body, null, Loc.Get("Common.Close")), owner);

    private static bool Present(ConfirmationDialog dialog, Window? owner)
    {
        var resolved = ResolveOwner(owner);
        if (resolved != null) dialog.Owner = resolved;
        else dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        dialog.FitToContent();
        return dialog.ShowDialog() == true;
    }

    /// <summary>
    /// An owned editor that is active keeps the confirmation above itself (UI-DISCARD-01), so
    /// Cancel returns focus there. A missing or hidden owner falls back to the active window.
    /// </summary>
    internal static Window? ResolveOwner(Window? owner)
    {
        var active = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);
        for (var candidate = active; owner != null && candidate != null; candidate = candidate.Owner)
            if (candidate == owner) return active;
        return owner is { IsVisible: true } ? owner : active;
    }

    // Short text keeps the compact 460x260 discard size; long reviews grow up to 75% of the
    // work area and then scroll inside the body while the actions stay fixed.
    private void FitToContent()
    {
        Root.Measure(new Size(Width, double.PositiveInfinity));
        var cap = Math.Max(Height, SystemParameters.WorkArea.Height * 0.75);
        var wanted = Math.Max(Height, Math.Ceiling(Root.DesiredSize.Height) + 8);
        Height = Math.Min(wanted, cap);
        if (wanted > cap) ResizeMode = ResizeMode.CanResize;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
