using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using NetworkProfileManager.Helpers;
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
    public static readonly DependencyProperty ApplyOnceLabelProperty = DependencyProperty.Register(
        nameof(ApplyOnceLabel), typeof(string), typeof(ProjectProfilesPanel), new PropertyMetadata("Apply once"));
    /// <summary>ADR-085: "Apply once to {adapter}" in the profile editor.</summary>
    public string ApplyOnceLabel { get => (string)GetValue(ApplyOnceLabelProperty); set => SetValue(ApplyOnceLabelProperty, value); }
    public static readonly DependencyProperty CanApplyOnceProperty = DependencyProperty.Register(
        nameof(CanApplyOnce), typeof(bool), typeof(ProjectProfilesPanel), new PropertyMetadata(false));
    public bool CanApplyOnce { get => (bool)GetValue(CanApplyOnceProperty); set => SetValue(CanApplyOnceProperty, value); }
    /// <summary>Applies frozen editor settings without storing them; true only when the apply completed.</summary>
    internal Func<ProjectProfile, Task<bool>>? ApplyOnce { get; set; }
    private bool _applyingOnce;
    /// <summary>Opens the in-page profile editor for a new profile (shared toolbar, ADR-078).</summary>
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
        if (DataContext is ProjectViewModel vm && vm.BeginProfileDraft(profile)) ShowEditor();
    }
    /// <summary>Opens the in-page editor for a new profile with prefilled values (IP Scanner draft, ADR-085).</summary>
    public bool AddProfile(ProjectProfileEditor seed)
    {
        if (DataContext is not ProjectViewModel vm || !vm.BeginProfileDraft(null, seed)) return false;
        ShowEditor();
        return true;
    }
    private DateTime _revealUntil;
    private void ShowEditor()
    {
        ProfileEditor.IsExpanded = true;
        // The section expands with an animation; keep its top at the top of the page while it grows.
        _revealUntil = DateTime.UtcNow.AddMilliseconds(600);
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(() =>
        {
            RevealEditor();
            Fields.FocusField(nameof(ProjectProfileEditor.Name), scroll: false);
        }));
    }
    private void ProfileEditor_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (DateTime.UtcNow < _revealUntil) RevealEditor();
    }
    private void RevealEditor()
    {
        if (!ProfileEditor.IsVisible) return;
        DependencyObject? parent = System.Windows.Media.VisualTreeHelper.GetParent(ProfileEditor);
        while (parent != null && parent is not ScrollViewer) parent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
        if (parent is not ScrollViewer page) { ProfileEditor.BringIntoView(); return; }
        page.ScrollToVerticalOffset(page.VerticalOffset + ProfileEditor.TranslatePoint(new Point(0, 0), page).Y);
    }
    private void KeepDraft_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectViewModel vm || vm.ProfileDraft is not { } draft) return;
        if (!vm.KeepProfileDraft() && draft.FirstInvalidField is { } field) Fields.FocusField(field);
    }
    private void CancelDraft_Click(object sender, RoutedEventArgs e) => (DataContext as ProjectViewModel)?.CancelProfileDraft();
    private void Preset_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProjectViewModel { ProfileDraft: { } draft } && (sender as FrameworkElement)?.Tag is VendorPreset preset)
            draft.ApplyPreset(preset);
    }
    private void PasteCidr_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ProjectViewModel { ProfileDraft: { } draft }) return;
        if (!draft.PasteAddressAndPrefix(ClipboardHelper.ReadText()))
        {
            NotificationService.Warning(Loc.Get("Uxs.CidrInvalid"));
            return;
        }
        NotificationService.Info(Loc.Format("Uxs.CidrFilled", draft.Address, draft.Prefix));
        Fields.FocusField(nameof(ProjectProfileEditor.Address), scroll: false);
    }
    // ADR-085: apply the form once without keeping it. The editor closes only after a completed apply.
    private async void ApplyOnce_Click(object sender, RoutedEventArgs e)
    {
        if (_applyingOnce || ApplyOnce == null || DataContext is not ProjectViewModel { ProfileDraft: { } draft } vm) return;
        if (vm.ProfileDraftForApplyOnce() is not { } profile)
        {
            if (draft.FirstInvalidField is { } field) Fields.FocusField(field);
            return;
        }
        _applyingOnce = true;
        try { if (await ApplyOnce(profile)) vm.CloseProfileDraftAfterApply(draft); }
        finally { _applyingOnce = false; }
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
