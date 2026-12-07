using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace NetworkProfileManager;

/// <summary>Adapter picker in the page header (ADR-087). Choosing an adapter only selects the target; it changes no settings.</summary>
public partial class MainWindow
{
    private void AdapterPickerPopup_Opened(object? sender, EventArgs e)
    {
        // While open, a click on the toggle must only close the popup (StaysOpen=False), not reopen it.
        AdapterPicker.IsHitTestVisible = false;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(AdapterPickerList.FocusSelectedAdapter));
    }

    private void AdapterPickerPopup_Closed(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => AdapterPicker.IsHitTestVisible = true));
        if (AdapterPickerPopup.IsKeyboardFocusWithin || Keyboard.FocusedElement == null) AdapterPicker.Focus();
    }

    private void AdapterPickerPopup_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        CloseAdapterPicker();
        e.Handled = true;
    }

    private void AdapterPickerList_AdapterChosen(object? sender, EventArgs e) => CloseAdapterPicker();

    internal void CloseAdapterPicker()
    {
        var hadFocus = AdapterPickerPopup.IsKeyboardFocusWithin;
        AdapterPicker.IsChecked = false;
        if (hadFocus) AdapterPicker.Focus();
    }
}
