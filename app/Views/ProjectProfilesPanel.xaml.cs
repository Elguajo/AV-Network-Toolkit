using System;
using System.Windows;
using System.Windows.Controls;
using NetworkProfileManager.Models;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views;

public partial class ProjectProfilesPanel : UserControl
{
    public ProjectProfilesPanel() => InitializeComponent();
    public static readonly DependencyProperty TargetLabelProperty = DependencyProperty.Register(
        nameof(TargetLabel), typeof(string), typeof(ProjectProfilesPanel), new PropertyMetadata("Apply"));
    public string TargetLabel { get => (string)GetValue(TargetLabelProperty); set => SetValue(TargetLabelProperty, value); }
    /// <summary>Profile id and whether to apply even when the adapter already matches (Apply again).</summary>
    public event Action<string, bool>? ApplyRequested;
    /// <summary>Opens the project profile editor for a new profile (shared toolbar, ADR-078).</summary>
    public void AddProfile() => Edit(null);
    private void More_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement button || button.ContextMenu == null) return;
        button.ContextMenu.DataContext = button.Tag;
        button.ContextMenu.PlacementTarget = button;
        button.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        button.ContextMenu.IsOpen = true;
    }
    private void Edit_Click(object sender, RoutedEventArgs e) => Edit((sender as FrameworkElement)?.Tag as ProjectProfile);
    private void Edit(ProjectProfile? profile)
    {
        if (DataContext is ProjectViewModel vm)
            new ProjectProfileDialog(vm, profile) { Owner = Window.GetWindow(this) }.ShowDialog();
    }
    // ADR-081: the main window applies through the short path; the profile is frozen there.
    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectViewModel && (sender as FrameworkElement)?.Tag is ProjectProfile profile)
            ApplyRequested?.Invoke(profile.Id, false);
    }
    private void ApplyAgain_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectViewModel && (sender as FrameworkElement)?.Tag is ProjectProfile profile)
            ApplyRequested?.Invoke(profile.Id, true);
    }
    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectViewModel vm || (sender as FrameworkElement)?.Tag is not ProjectProfile profile) return;
        vm.SelectedProfile = profile;
        if (vm.SelectedProfile?.Id == profile.Id && vm.DeleteProfileCommand.CanExecute(null)) vm.DeleteProfileCommand.Execute(null);
    }
}
