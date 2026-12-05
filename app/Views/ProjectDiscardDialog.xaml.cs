using System.Windows;
using NetworkProfileManager.Helpers;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Views;

public partial class ProjectDiscardDialog : Wpf.Ui.Controls.FluentWindow
{
    internal ProjectDiscardDialog()
    {
        InitializeComponent();
        Loaded += (_, _) => CancelButton.Focus();
    }

    /// <summary>Closing a project tab: Save / Don't save / Cancel (UI-PROJECT-TABS-01).</summary>
    internal ProjectDiscardDialog(string projectName) : this()
    {
        Heading.Text = Loc.Format("Tabs.CloseUnsaved", projectName);
        Hint.SetResourceReference(System.Windows.Controls.TextBlock.TextProperty, "Tabs.CloseUnsavedHint");
        SaveButton.Visibility = Visibility.Visible;
        SaveButton.Appearance = Wpf.Ui.Controls.ControlAppearance.Primary;
        CancelButton.Appearance = Wpf.Ui.Controls.ControlAppearance.Secondary;
        DiscardButton.SetResourceReference(ContentProperty, "Tabs.DontSave");
        DiscardButton.SetResourceReference(System.Windows.Automation.AutomationProperties.NameProperty, "Tabs.DontSave");
    }

    internal ProjectCloseChoice Choice { get; private set; } = ProjectCloseChoice.Cancel;

    private void Save_Click(object sender, RoutedEventArgs e) { Choice = ProjectCloseChoice.Save; DialogResult = true; }
    private void Discard_Click(object sender, RoutedEventArgs e) { Choice = ProjectCloseChoice.DontSave; DialogResult = true; }
    private void Cancel_Click(object sender, RoutedEventArgs e) { Choice = ProjectCloseChoice.Cancel; DialogResult = false; }
}
