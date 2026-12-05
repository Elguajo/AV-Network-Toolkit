using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NetworkProfileManager
{
    /// <summary>
    /// Folder-style workspace section tabs (UI-SECTION-TABS-01): the selected tab and the section panel share the
    /// Card fill and stroke. The panel's top stroke is clipped open under the selected tab, and its top-left corner
    /// is square while the selected tab starts at the panel's left edge, so tab and panel read as one shape.
    /// </summary>
    public partial class MainWindow
    {
        private Rect _sectionGap = Rect.Empty;
        private Size _sectionPanelSize;

        private void WorkspaceTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ReferenceEquals(e.OriginalSource, WorkspaceTabs)) UpdateSectionPanelJoin();
        }

        private void WorkspaceTabs_LayoutUpdated(object? sender, EventArgs e) => UpdateSectionPanelJoin();

        internal void UpdateSectionPanelJoin()
        {
            if (WorkspaceTabs?.Template?.FindName("SectionPanelStroke", WorkspaceTabs) is not Border stroke
                || WorkspaceTabs.Template.FindName("SectionPanelFill", WorkspaceTabs) is not Border fill) return;
            var size = new Size(stroke.ActualWidth, stroke.ActualHeight);
            var gap = Rect.Empty;
            if (WorkspaceTabs.ItemContainerGenerator.ContainerFromIndex(WorkspaceTabs.SelectedIndex) is TabItem tab
                && tab.IsVisible && stroke.IsVisible && size.Width > 0 && tab.ActualWidth > 2)
            {
                var left = tab.TranslatePoint(new Point(), stroke).X;
                // Leave the tab's own side strokes in place: open only the run between them.
                gap = new Rect(Math.Max(0, left + 1), 0, Math.Max(0, tab.ActualWidth - 2), 1.5);
            }
            if (gap == _sectionGap && size == _sectionPanelSize) return;
            _sectionGap = gap;
            _sectionPanelSize = size;

            var joined = !gap.IsEmpty && gap.X < 1.5;
            var corner = joined ? new CornerRadius(0, 8, 8, 8) : new CornerRadius(8);
            if (stroke.CornerRadius != corner) stroke.CornerRadius = corner;
            if (fill.CornerRadius != corner) fill.CornerRadius = corner;
            stroke.Clip = gap.IsEmpty
                ? null
                : new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(size)), new RectangleGeometry(gap));
        }
    }
}
