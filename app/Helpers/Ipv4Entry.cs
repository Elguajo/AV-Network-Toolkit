using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NetworkProfileManager.ViewModels;

namespace NetworkProfileManager.Helpers;

public static class Ipv4Entry
{
    public static readonly DependencyProperty EnabledProperty = DependencyProperty.RegisterAttached(
        "Enabled", typeof(bool), typeof(Ipv4Entry), new PropertyMetadata(false, OnEnabledChanged));

    public static bool GetEnabled(DependencyObject element) => (bool)element.GetValue(EnabledProperty);
    public static void SetEnabled(DependencyObject element, bool value) => element.SetValue(EnabledProperty, value);

    private static void OnEnabledChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not TextBox box) return;
        if ((bool)e.NewValue) box.PreviewTextInput += InsertDot;
        else box.PreviewTextInput -= InsertDot;
    }

    private static void InsertDot(object sender, TextCompositionEventArgs e)
    {
        if (e.Text.Length != 1 || e.Text[0] is < '0' or > '9'
            || sender is not TextBox box || !box.IsEnabled || box.IsReadOnly
            || box.SelectionStart != box.Text.Length || box.Text.Length is < 3 or > 11)
            return;

        var octets = box.Text.Split('.');
        if (octets.Length >= 4 || octets[^1].Length != 3 || !octets.All(octet =>
            byte.TryParse(octet, NumberStyles.None, CultureInfo.InvariantCulture, out _)
            && (octet.Length == 1 || octet[0] != '0')))
            return;

        int end = box.Text.Length;
        box.SelectedText = "." + e.Text;
        box.CaretIndex = end + 2;
        e.Handled = true;
    }

    internal static bool TryReadCidr(string text, out string address, out string mask)
    {
        address = mask = "";
        var parts = text.Trim().Split('/');
        if (parts.Length != 2 || !System.Net.IPAddress.TryParse(parts[0], out var ip)
            || !AdapterViewModel.IsCanonicalIp(parts[0]) || ip.ToString() != parts[0]
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int prefix)
            || prefix is < 1 or > 30)
            return false;

        uint bits = uint.MaxValue << (32 - prefix);
        address = parts[0];
        mask = $"{bits >> 24}.{(bits >> 16) & 255}.{(bits >> 8) & 255}.{bits & 255}";
        return true;
    }
}
