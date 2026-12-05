using System;
using System.Windows;
using System.Windows.Controls;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views;

public partial class ProjectApplyView : UserControl
{
    private Action? _close;
    public ProjectApplyView() => InitializeComponent();

    // Production composition shared by the Link-Local page and ProjectApplyWindow. Creating the
    // view model only prepares the action; adapters are enumerated by an explicit RefreshAsync.
    internal static ProjectApplyViewModel CreateViewModel(Func<Window?> owner, ProjectProfile? profile, ProjectDevice? device,
        string projectName = "", bool linkLocalTool = false, Guid? targetAdapterId = null)
    {
        var observation = WindowsProjectApplyObservation.Shared;
        var journal = new ProjectApplyJournal();
        ProjectApplyViewModel? vm = null;
        var dialogs = new ApplyDialogs(owner, () => vm?.WindowTitle);
        vm = new ProjectApplyViewModel(profile, device, new WindowsProjectApplyBoundary(), journal,
            new DefaultBrowserLauncher(), async token => await observation.EnumerateAsync(token), journal.ReadSnapshots, dialogs, projectName: projectName, linkLocalTool: linkLocalTool, targetAdapterId: targetAdapterId,
            readPage: journal.ReadSnapshots, hasMore: () => journal.HasMore, unreadable: () => journal.UnreadableCount, readOutcome: journal.ReadOutcomeState);
        return vm;
    }

    /// <summary>Shows the footer Close button only when the view is hosted in its own window.</summary>
    internal Action? CloseAction
    {
        set { _close = value; CloseButton.Visibility = value == null ? Visibility.Collapsed : Visibility.Visible; }
    }
    private void Close_Click(object sender, RoutedEventArgs e) => _close?.Invoke();

    private sealed class ApplyDialogs(Func<Window?> owner, Func<string?> title) : IProjectApplyDialogs
    {
        public bool Confirm(string review, bool recovery)
        {
            var window = owner();
            var caption = recovery ? Loc.Get("Apply.Recovery") : title() ?? window?.Title ?? Loc.Get("Apply.Title");
            return (window == null
                ? System.Windows.MessageBox.Show(review, caption, MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel)
                : System.Windows.MessageBox.Show(window, review, caption, MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel))
                == MessageBoxResult.OK;
        }
    }
}
