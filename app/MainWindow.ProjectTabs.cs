using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.Models;
using NetworkProfileManager.Services;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager
{
    /// <summary>Browser-style project tabs in the project bar (UI-PROJECT-TABS-01 / ADR-079).</summary>
    public partial class MainWindow
    {
        // Session save: 2 s after the last change, and at most 10 s after the first unsaved one while edits continue.
        internal static readonly TimeSpan SessionDelay = TimeSpan.FromSeconds(2), SessionMaxDelay = TimeSpan.FromSeconds(10);
        private readonly Dictionary<ProjectViewModel, Action<ProjectProfile, ProjectDevice>> _applyHandlers = new();
        private DispatcherTimer? _sessionTimer;
        private DateTime? _sessionPendingSince;
        private Point _dragStart;
        private TabItem? _dragCandidate;

        private void InitializeProjectTabs()
        {
            foreach (var tab in ProjectTabs.Tabs) AttachTab(tab);
            ProjectTabs.Tabs.CollectionChanged += (_, _) => { FitProjectTabStrip(); UpdateProjectPageCorner(); };
            ProjectTabs.TabAdded += AttachTab;
            ProjectTabs.TabRemoved += DetachTab;
            ProjectTabs.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName != nameof(ProjectTabsViewModel.Active)) return;
                Project = ProjectTabs.Active;
                UpdateWindowTitle();
                UpdateProjectPageCorner();
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(BringActiveTabIntoView));
            };
            ProjectTabs.RestoreSession();
            Project = ProjectTabs.Active;
            UpdateWindowTitle();
            UpdateProjectPageCorner();
            RegisterProjectTabKeys();
            if (ProjectTabs.PersistsSession)
            {
                // Debounced draft autosave so a crash or power loss loses at most a few seconds.
                _sessionTimer = new DispatcherTimer(DispatcherPriority.Background);
                _sessionTimer.Tick += (_, _) => SaveSessionNow();
                ProjectTabs.SessionChanged += ScheduleSessionSave;
                Closed += (_, _) => _sessionTimer.Stop();
            }
        }

        private void ScheduleSessionSave()
        {
            if (_sessionTimer == null) return;
            var now = DateTime.UtcNow;
            _sessionPendingSince ??= now;
            var remaining = _sessionPendingSince.Value + SessionMaxDelay - now;
            _sessionTimer.Stop();
            _sessionTimer.Interval = remaining < SessionDelay ? (remaining > TimeSpan.Zero ? remaining : TimeSpan.FromMilliseconds(1)) : SessionDelay;
            _sessionTimer.Start();
        }

        private void SaveSessionNow()
        {
            _sessionTimer?.Stop();
            _sessionPendingSince = null;
            if (ProjectTabs.IsSessionChanged) ProjectTabs.SaveSession();
        }

        /// <summary>Taskbar and title bar name the active project (browser convention); an empty new project shows the app name.</summary>
        private void UpdateWindowTitle()
        {
            var app = Loc.Get("App.Title");
            var project = ProjectTabs.Active;
            Title = project.IsPristine ? app : Loc.Format("Tabs.TitleFormat", project.ProjectName, app);
        }

        private void ActiveTabChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (ReferenceEquals(sender, ProjectTabs.Active) && e.PropertyName is nameof(ProjectViewModel.ProjectName)
                or nameof(ProjectViewModel.IsPristine) or nameof(ProjectViewModel.HasUnsavedChanges)) UpdateWindowTitle();
        }

        /// <summary>Windows logoff/shutdown or a settings change: keep the session now, without prompts.</summary>
        internal void SaveProjectSession()
        {
            _sessionTimer?.Stop();
            _sessionPendingSince = null;
            ProjectTabs.SaveSession();
        }

        private void AttachTab(ProjectViewModel tab)
        {
            if (_applyHandlers.ContainsKey(tab)) return;
            Action<ProjectProfile, ProjectDevice> handler = (profile, device) => ShowProjectApply(tab, profile, device);
            _applyHandlers[tab] = handler;
            tab.ApplyAndOpenRequested += handler;
            tab.PropertyChanged += ActiveTabChanged;
        }

        private void DetachTab(ProjectViewModel tab)
        {
            if (!_applyHandlers.Remove(tab, out var handler)) return;
            tab.ApplyAndOpenRequested -= handler;
            tab.PropertyChanged -= ActiveTabChanged;
            if (_projectWindow != null && ReferenceEquals(_projectWindow.DataContext, tab)) _projectWindow.Close();
        }

        private void RegisterProjectTabKeys()
        {
            void Bind(Key key, ModifierKeys modifiers, Action action) =>
                InputBindings.Add(new KeyBinding(new Commands.RelayCommand(_ => action()), key, modifiers));
            Bind(Key.T, ModifierKeys.Control, () => ProjectTabs.NewTab());
            Bind(Key.W, ModifierKeys.Control, () => ProjectTabs.Close(ProjectTabs.Active));
            Bind(Key.T, ModifierKeys.Control | ModifierKeys.Shift, () => { if (ProjectTabs.ReopenClosed()) ProjectOpened_Click(this, new RoutedEventArgs()); });
            Bind(Key.O, ModifierKeys.Control, () => { if (Project.OpenCommand.CanExecute(null)) Project.OpenCommand.Execute(null); });
            Bind(Key.S, ModifierKeys.Control, () => { if (Project.SaveCommand.CanExecute(null)) Project.SaveCommand.Execute(null); });
            Bind(Key.PageUp, ModifierKeys.Control | ModifierKeys.Shift, () => ProjectTabs.MoveActive(-1));
            Bind(Key.PageDown, ModifierKeys.Control | ModifierKeys.Shift, () => ProjectTabs.MoveActive(1));
            // Ctrl+Tab belongs to project tabs (browser convention). The section TabControl would
            // otherwise consume it while focus is inside the workspace, so intercept it first.
            PreviewKeyDown += (_, e) => { if (HandleProjectTabKey(e.Key, Keyboard.Modifiers)) e.Handled = true; };
        }

        /// <summary>Ctrl+Tab / Ctrl+Shift+Tab: next/previous project tab.</summary>
        internal bool HandleProjectTabKey(Key key, ModifierKeys modifiers)
        {
            if (key != Key.Tab || (modifiers & ModifierKeys.Control) == 0 || (modifiers & ModifierKeys.Alt) != 0) return false;
            if (ProjectTabs.Tabs.Count < 2) return false;
            ProjectTabs.Cycle((modifiers & ModifierKeys.Shift) != 0 ? -1 : 1);
            return true;
        }

        // ── Close, menus ───────────────────────────────────────────────────

        private static ProjectViewModel? TabOf(object sender) => (sender as FrameworkElement)?.DataContext as ProjectViewModel;

        private void CloseTab_Click(object sender, RoutedEventArgs e)
        {
            if (TabOf(sender) is { } tab) ProjectTabs.Close(tab);
            e.Handled = true;
        }
        private void TabMenuSave_Click(object sender, RoutedEventArgs e)
        {
            if (TabOf(sender) is not { } tab) return;
            ProjectTabs.Active = tab;
            if (tab.SaveCommand.CanExecute(null)) tab.SaveCommand.Execute(null);
        }
        private void TabMenuSaveAs_Click(object sender, RoutedEventArgs e)
        {
            if (TabOf(sender) is not { } tab) return;
            ProjectTabs.Active = tab;
            tab.SaveAsCommand.Execute(null);
        }
        private void TabMenuRename_Click(object sender, RoutedEventArgs e) { if (TabOf(sender) is { } tab) StartRename(tab); }

        // ── Inline rename ──────────────────────────────────────────────────

        private void StartRename(ProjectViewModel tab)
        {
            if (tab.IsApplying) return;
            foreach (var other in ProjectTabs.Tabs) other.IsRenaming = false;
            ProjectTabs.Active = tab;
            tab.IsRenaming = true;
        }

        private void ProjectTab_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left || sender is not TabItem { DataContext: ProjectViewModel tab }) return;
            // The close button and the rename box keep their own double-click.
            for (var node = e.OriginalSource as DependencyObject; node != null && !ReferenceEquals(node, sender); node = System.Windows.Media.VisualTreeHelper.GetParent(node))
                if (node is ButtonBase or TextBox) return;
            StartRename(tab);
            e.Handled = true;
        }

        private void ProjectTab_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.F2 || Keyboard.Modifiers != ModifierKeys.None || sender is not TabItem { DataContext: ProjectViewModel tab }
                || e.OriginalSource is TextBox) return;
            StartRename(tab);
            e.Handled = true;
        }

        private void RenameBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (sender is not TextBox { DataContext: ProjectViewModel tab } box || !box.IsVisible) return;
            box.Text = tab.ProjectName;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { box.Focus(); box.SelectAll(); }));
        }

        private void RenameBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (sender is not TextBox { DataContext: ProjectViewModel tab } box || !tab.IsRenaming) return;
            if (e.Key == Key.Enter) { tab.Rename(box.Text); FocusActiveTab(); e.Handled = true; }
            else if (e.Key == Key.Escape) { tab.IsRenaming = false; FocusActiveTab(); e.Handled = true; }
        }

        private void RenameBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            if (sender is TextBox { DataContext: ProjectViewModel tab } box && tab.IsRenaming) tab.Rename(box.Text);
        }

        private void FocusActiveTab()
        {
            if (ProjectTabStrip?.ItemContainerGenerator.ContainerFromItem(ProjectTabs.Active) is TabItem item) item.Focus();
        }

        // ── Empty bar: double-click for a new project, drop project files to open them ──

        private void ProjectBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2) return;
            for (var node = e.OriginalSource as DependencyObject; node != null && !ReferenceEquals(node, sender); node = System.Windows.Media.VisualTreeHelper.GetParent(node))
                if (node is TabItem or ButtonBase or TextBox) return;
            ProjectTabs.NewTab();
            e.Handled = true;
        }

        /// <summary>Project files from Explorer: the same extensions as Open project; each file is validated by the regular open.</summary>
        internal static IReadOnlyList<string> DroppedProjectFiles(IDataObject data)
        {
            if (!data.GetDataPresent(DataFormats.FileDrop) || data.GetData(DataFormats.FileDrop) is not string[] files) return Array.Empty<string>();
            return files.Where(f => f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
                .Take(ProjectTabsViewModel.MaxTabs).ToList();
        }

        private void ProjectBar_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(ProjectViewModel))) return; // tab reorder is handled by the tabs
            e.Effects = DroppedProjectFiles(e.Data).Count > 0 ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void ProjectBar_Drop(object sender, DragEventArgs e)
        {
            var files = DroppedProjectFiles(e.Data);
            if (files.Count == 0) return;
            e.Handled = true;
            OpenProjectFiles(files);
        }

        /// <summary>Opens each file in a tab (duplicates activate their tab). Never changes network settings.</summary>
        internal void OpenProjectFiles(IReadOnlyList<string> files)
        {
            bool opened = false;
            foreach (var file in files)
            {
                if (!ProjectTabs.CanAddTab && !ProjectTabs.Active.IsPristine && !ProjectTabs.Tabs.Any(t => ProjectTabsViewModel.SamePath(t.SavedPath, file)))
                {
                    ProjectTabs.Active.ReportError(Loc.Format("Tabs.Limit", ProjectTabsViewModel.MaxTabs));
                    break;
                }
                opened |= ProjectTabs.OpenPath(file);
            }
            if (opened) ProjectOpened_Click(this, new RoutedEventArgs());
        }

        private void TabMenuClose_Click(object sender, RoutedEventArgs e) { if (TabOf(sender) is { } tab) ProjectTabs.Close(tab); }
        private void TabMenuCloseOthers_Click(object sender, RoutedEventArgs e) { if (TabOf(sender) is { } tab) ProjectTabs.CloseOthers(tab); }
        private void TabMenuCloseRight_Click(object sender, RoutedEventArgs e) { if (TabOf(sender) is { } tab) ProjectTabs.CloseToRight(tab); }
        private void TabMenuCopyPath_Click(object sender, RoutedEventArgs e)
        {
            if (TabOf(sender)?.SavedPath is not { } path) return;
            if (ClipboardHelper.TrySetText(path)) NotificationService.Info(Loc.Format("Status.Copied", path));
            else NotificationService.Warning(Loc.Get("Status.CopyFailed"));
        }
        private void TabMenuShowInFolder_Click(object sender, RoutedEventArgs e)
        {
            if (TabOf(sender)?.SavedPath is { } path) ShowInExplorer(path, select: true);
        }
        private void ReopenClosed_Click(object sender, RoutedEventArgs e)
        {
            if (ProjectTabs.ReopenClosed()) ProjectOpened_Click(this, new RoutedEventArgs());
        }
        private void ShowDrafts_Click(object sender, RoutedEventArgs e)
        {
            if (ProjectTabs.DraftsDirectory is not { } folder) return;
            try { Directory.CreateDirectory(folder); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return; }
            ShowInExplorer(folder, select: false);
        }

        // Explorer receives a single validated local path as one argument; nothing else is executed.
        private static void ShowInExplorer(string path, bool select)
        {
            try
            {
                var full = Path.GetFullPath(path);
                if (select ? !File.Exists(full) : !Directory.Exists(full)) return;
                var start = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
                if (select) start.ArgumentList.Add("/select," + full); else start.ArgumentList.Add(full);
                Process.Start(start)?.Dispose();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException
                or NotSupportedException or System.ComponentModel.Win32Exception)
            { NotificationService.Warning(Loc.Get("Tabs.ShowFailed")); }
        }

        // ── Overflow and scrolling ─────────────────────────────────────────

        // Browser-like sizing: tabs share the bar evenly between these widths; below the minimum the strip scrolls.
        internal const double ProjectTabMaxWidth = 200, ProjectTabMinWidth = 72, ProjectTabIconWidth = 120;
        public static readonly DependencyProperty ProjectTabsCompactProperty =
            DependencyProperty.Register(nameof(ProjectTabsCompact), typeof(bool), typeof(MainWindow));
        /// <summary>Narrow tabs drop the folder icon so the name stays readable (browser behavior).</summary>
        public bool ProjectTabsCompact
        {
            get => (bool)GetValue(ProjectTabsCompactProperty);
            private set => SetValue(ProjectTabsCompactProperty, value);
        }
        public static readonly DependencyProperty ProjectTabWidthProperty =
            DependencyProperty.Register(nameof(ProjectTabWidth), typeof(double), typeof(MainWindow), new PropertyMetadata(ProjectTabMaxWidth));
        public double ProjectTabWidth
        {
            get => (double)GetValue(ProjectTabWidthProperty);
            private set => SetValue(ProjectTabWidthProperty, value);
        }

        private void ProjectTabHost_SizeChanged(object sender, SizeChangedEventArgs e) => FitProjectTabStrip();

        private void FitProjectTabStrip()
        {
            if (ProjectBar == null || ProjectTabStrip == null || ProjectBarActions == null) return;
            // Measure from the outer bar, whose width never depends on the tabs, so sizing cannot feed back
            // into layout. Room for "+" and the all-tabs button is always reserved (they share one size).
            double buttons = 2 * (NewProject.ActualWidth + NewProject.Margin.Left + NewProject.Margin.Right);
            double available = ProjectBar.ActualWidth - ProjectBar.Padding.Left - ProjectBar.Padding.Right
                - ProjectBarActions.ActualWidth - ProjectTabHost.Margin.Left - ProjectTabHost.Margin.Right - buttons;
            available = Math.Max(ProjectTabStrip.MinWidth, Math.Floor(available));
            if (Math.Abs(ProjectTabStrip.MaxWidth - available) > 0.5) ProjectTabStrip.MaxWidth = available;
            const double gap = 2; // TabItem right margin
            // Layout rounding at fractional scaling (e.g. 125–150 %) can widen each tab by up to one device pixel.
            const double roundingSlack = 1;
            var count = Math.Max(1, ProjectTabs.Tabs.Count);
            var width = Math.Floor(Math.Clamp(available / count - gap - roundingSlack, ProjectTabMinWidth, ProjectTabMaxWidth));
            if (Math.Abs(ProjectTabWidth - width) > 0.5) ProjectTabWidth = width;
            ProjectTabsCompact = width < ProjectTabIconWidth;
        }

        private void ProjectTabScroller_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (sender is not ScrollViewer scroller) return;
            var overflow = scroller.ExtentWidth > scroller.ViewportWidth + 0.5;
            var visibility = overflow ? Visibility.Visible : Visibility.Collapsed;
            if (ProjectTabList.Visibility != visibility) ProjectTabList.Visibility = visibility;
            _tabStripOffset = scroller.HorizontalOffset;
            UpdateProjectPageCorner();
        }

        private double _tabStripOffset;

        // The first tab starts at the page's left edge; while it is selected and not scrolled away,
        // the page's top-left corner is square so the tab joins the page without a notch.
        private void UpdateProjectPageCorner()
        {
            if (ProjectPage == null) return;
            var joined = ProjectTabs.Tabs.Count > 0 && ReferenceEquals(ProjectTabs.Tabs[0], ProjectTabs.Active) && _tabStripOffset < 0.5;
            var corner = joined ? new CornerRadius(0, 8, 8, 8) : new CornerRadius(8);
            if (ProjectPage.CornerRadius != corner) ProjectPage.CornerRadius = corner;
        }

        private void ProjectTabScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is not ScrollViewer scroller || scroller.ExtentWidth <= scroller.ViewportWidth) return;
            scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - e.Delta / 2.0);
            e.Handled = true;
        }

        private void BringActiveTabIntoView()
        {
            if (ProjectTabStrip?.ItemContainerGenerator.ContainerFromItem(ProjectTabs.Active) is TabItem item) item.BringIntoView();
        }

        private void ProjectTabList_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement button || button.ContextMenu is not { } menu) return;
            menu.Items.Clear();
            foreach (var tab in ProjectTabs.Tabs)
            {
                var item = new MenuItem
                {
                    Header = (tab.HasUnsavedChanges ? "● " : "") + tab.ProjectName.Replace("_", "__"),
                    ToolTip = tab.FilePath, IsCheckable = false, IsChecked = ReferenceEquals(tab, ProjectTabs.Active)
                };
                System.Windows.Automation.AutomationProperties.SetName(item, tab.TabAccessibleName);
                item.Click += (_, _) => ProjectTabs.Active = tab;
                menu.Items.Add(item);
            }
            menu.PlacementTarget = button;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }

        // ── Middle-click close and drag to reorder ─────────────────────────

        private void ProjectTab_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not TabItem { DataContext: ProjectViewModel tab } item || tab.IsRenaming) return;
            if (e.ChangedButton == MouseButton.Middle)
            {
                ProjectTabs.Close(tab);
                e.Handled = true;
                return;
            }
            if (e.ChangedButton == MouseButton.Left) { _dragStart = e.GetPosition(this); _dragCandidate = item; }
        }

        private void ProjectTab_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_dragCandidate == null || !ReferenceEquals(sender, _dragCandidate)) return;
            if (e.LeftButton != MouseButtonState.Pressed) { _dragCandidate = null; return; }
            var delta = e.GetPosition(this) - _dragStart;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            var source = _dragCandidate;
            _dragCandidate = null;
            if (source.DataContext is ProjectViewModel tab && ProjectTabs.Tabs.Count > 1)
                DragDrop.DoDragDrop(source, new DataObject(typeof(ProjectViewModel), tab), DragDropEffects.Move);
            ClearDropMarkers();
        }

        private static bool BeforeHalf(TabItem target, DragEventArgs e) => e.GetPosition(target).X < target.ActualWidth / 2;

        private void ProjectTab_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(typeof(ProjectViewModel))) return; // files from Explorer: handled by the bar
            if (sender is not TabItem target || e.Data.GetData(typeof(ProjectViewModel)) is not ProjectViewModel dragged
                || !ProjectTabs.Tabs.Contains(dragged))
            { e.Effects = DragDropEffects.None; e.Handled = true; return; }
            e.Effects = DragDropEffects.Move;
            ClearDropMarkers();
            if (!ReferenceEquals(target.DataContext, dragged)) target.Tag = BeforeHalf(target, e) ? "before" : "after";
            e.Handled = true;
        }

        private void ProjectTab_DragLeave(object sender, DragEventArgs e)
        {
            if (sender is TabItem target) target.Tag = null;
        }

        private void ProjectTab_Drop(object sender, DragEventArgs e)
        {
            ClearDropMarkers();
            if (sender is not TabItem { DataContext: ProjectViewModel target } item
                || e.Data.GetData(typeof(ProjectViewModel)) is not ProjectViewModel dragged || ReferenceEquals(target, dragged)) return;
            int from = ProjectTabs.Tabs.IndexOf(dragged), to = ProjectTabs.Tabs.IndexOf(target);
            if (from < 0 || to < 0) return;
            if (!BeforeHalf(item, e)) to++;
            if (from < to) to--;
            ProjectTabs.Move(dragged, to);
            ProjectTabs.Active = dragged;
            e.Handled = true;
        }

        private void ClearDropMarkers()
        {
            if (ProjectTabStrip == null) return;
            foreach (var tab in ProjectTabs.Tabs)
                if (ProjectTabStrip.ItemContainerGenerator.ContainerFromItem(tab) is TabItem item) item.Tag = null;
        }
    }
}
