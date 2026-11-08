using System.Windows;
using System.Windows.Controls;
using NetworkProfileManager.Models;

namespace NetworkProfileManager.Views
{
    public partial class HistoryPanel : UserControl
    {
        public HistoryPanel() => InitializeComponent();

        private async void HistoryDetails_Click(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement { Tag: HistoryEntry entry } && Window.GetWindow(this) is MainWindow main)
                await main.ShowHistoryDetailsAsync(entry);
        }
    }
}
