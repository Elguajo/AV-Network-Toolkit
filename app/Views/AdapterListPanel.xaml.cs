using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views
{
    public partial class AdapterListPanel : UserControl
    {
        public AdapterListPanel()
        {
            InitializeComponent();
            AdapterList.AddHandler(Keyboard.KeyDownEvent, new KeyEventHandler(AdapterList_KeyDown), handledEventsToo: true);
        }

        private async void AdapterList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is MainViewModel vm && e.OriginalSource is DependencyObject source
                && ItemsControl.ContainerFromElement(AdapterList, source) is ListBoxItem { DataContext: AdapterViewModel adapter })
                await vm.WarmUpApplyForAdapterAsync(adapter);
        }

        private async void AdapterList_KeyDown(object sender, KeyEventArgs e)
        {
            // The list has already handled keyboard navigation by this point.
            if (e.Key is (Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown)
                && DataContext is MainViewModel vm && AdapterList.SelectedItem is AdapterViewModel adapter)
                await vm.WarmUpApplyForAdapterAsync(adapter);
        }

        private void HideSidebar_Click(object sender, RoutedEventArgs e)
        {
            if (Window.GetWindow(this) is MainWindow window) window.IsSidebarExpanded = false;
        }

        private void Options_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not FrameworkElement button || button.ContextMenu == null) return;
            button.ContextMenu.PlacementTarget = button;
            button.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            button.ContextMenu.IsOpen = true;
        }
    }
}
