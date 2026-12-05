using System;
using System.Collections;
using System.Globalization;
using System.Windows.Data;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Converters;

/// <summary>
/// "Ctrl+1".."Ctrl+5" for the first five profiles of a project, empty after that (ADR-081).
/// Values: the profile, its list, and the list's Count (only so the label updates when rows move).
/// </summary>
public sealed class ProfileShortcutConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[1] is not IList list) return "";
        int index = list.IndexOf(values[0]);
        return index >= 0 && index < MainViewModel.HotkeyProfileCount ? $"Ctrl+{index + 1}" : "";
    }
    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
