using System;
using System.ComponentModel;
using System.Windows;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views;

public partial class ProjectApplyWindow : Wpf.Ui.Controls.FluentWindow
{
    // No parameterless production composition: smoke tests provide all boundaries.
    public ProjectApplyWindow(ProjectApplyViewModel viewModel)
    { InitializeComponent(); DataContext = viewModel; View.CloseAction = Close; }

    internal static ProjectApplyWindow Create(ProjectProfile? profile, ProjectDevice? device, string projectName = "", bool linkLocalTool = false, Guid? targetAdapterId = null)
    {
        ProjectApplyWindow? window = null;
        var vm = ProjectApplyView.CreateViewModel(() => window, profile, device, projectName, linkLocalTool, targetAdapterId);
        window = new ProjectApplyWindow(vm);
        // Enumerate only after entering this explicit action; no automatic selection.
        window.Loaded += async (_, _) => await vm.RefreshAsync();
        return window;
    }
    protected override void OnClosing(CancelEventArgs e)
    {
        if (DataContext is ProjectApplyViewModel { IsBusy: true } vm) { vm.Cancel(); e.Cancel = true; }
        base.OnClosing(e);
    }
    public bool ConfirmApplicationExit()
    {
        if (DataContext is ProjectApplyViewModel { IsBusy: true } vm) { vm.Cancel(); return false; }
        return true;
    }
}
