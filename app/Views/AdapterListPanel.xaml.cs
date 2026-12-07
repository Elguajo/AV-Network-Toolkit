using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views
{
    /// <summary>The adapter list shown in the page header's adapter picker (ADR-087).</summary>
    public partial class AdapterListPanel : UserControl
    {
        /// <summary>The user picked an adapter with a click or Enter; the picker closes.</summary>
        public event EventHandler? AdapterChosen;

        public AdapterListPanel()
        {
            InitializeComponent();
            AdapterList.AddHandler(Keyboard.KeyDownEvent, new KeyEventHandler(AdapterList_KeyDown), handledEventsToo: true);
        }

        /// <summary>Keyboard focus to the selected adapter (or the first one) when the picker opens.</summary>
        public void FocusSelectedAdapter()
        {
            var item = AdapterList.SelectedItem ?? (AdapterList.Items.Count > 0 ? AdapterList.Items[0] : null);
            if (item == null) { AdapterList.Focus(); return; }
            AdapterList.ScrollIntoView(item);
            AdapterList.UpdateLayout();
            if (AdapterList.ItemContainerGenerator.ContainerFromItem(item) is ListBoxItem container) container.Focus();
            else AdapterList.Focus();
        }

        private async void AdapterList_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is MainViewModel vm && e.OriginalSource is DependencyObject source
                && ItemsControl.ContainerFromElement(AdapterList, source) is ListBoxItem { DataContext: AdapterViewModel adapter })
                await vm.WarmUpApplyForAdapterAsync(adapter);
        }

        private void AdapterList_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(AdapterList, source) is ListBoxItem)
                AdapterChosen?.Invoke(this, EventArgs.Empty);
        }

        private async void AdapterList_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && AdapterList.SelectedItem != null)
            {
                AdapterChosen?.Invoke(this, EventArgs.Empty);
                e.Handled = true;
                return;
            }
            // The list has already handled keyboard navigation by this point.
            if (e.Key is (Key.Up or Key.Down or Key.Home or Key.End or Key.PageUp or Key.PageDown)
                && DataContext is MainViewModel vm && AdapterList.SelectedItem is AdapterViewModel adapter)
                await vm.WarmUpApplyForAdapterAsync(adapter);
        }
    }
}
