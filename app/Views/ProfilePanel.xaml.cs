using System.Windows;
using System.Windows.Controls;

namespace NetworkProfileManager.Views
{
    // ADR-081: Add opens the project profile editor; Export saves the project file (profiles live there).
    public partial class ProfilePanel : UserControl
    {
        public ProfilePanel() => InitializeComponent();

        private void Add_Click(object sender, RoutedEventArgs e)
        {
            if (Window.GetWindow(this) is MainWindow window) window.AddProjectProfile();
        }

        private void Export_Click(object sender, RoutedEventArgs e)
        {
            if (Window.GetWindow(this) is MainWindow window && window.Project.SaveAsCommand.CanExecute(null))
                window.Project.SaveAsCommand.Execute(null);
        }
    }
}
