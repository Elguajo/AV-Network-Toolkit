using System;
using System.Windows;
using System.Windows.Media;
using Wpf.Ui.Appearance;

namespace NetworkProfileManager.Helpers;

internal static class PrimaryButtonContrast
{
    private const string TextKey = "AccentButtonForeground";
    private const string HoverKey = "AccentButtonBackgroundPointerOver";
    private const string PressedKey = "AccentButtonBackgroundPressed";
    private const string PressedTextKey = "AccentButtonForegroundPointerOver";

    internal static void Apply(ApplicationTheme theme)
    {
        if (Application.Current is not { } app) return;
        var resources = app.Resources;
        if (theme == ApplicationTheme.HighContrast)
        {
            resources.Remove(TextKey);
            resources.Remove(HoverKey);
            resources.Remove(PressedKey);
            resources.Remove(PressedTextKey);
            return;
        }

        if (app.TryFindResource("AccentFillColorDefaultBrush") is not SolidColorBrush fill
            || app.TryFindResource("AccentFillColorSecondaryBrush") is not SolidColorBrush hover
            || app.TryFindResource("AccentFillColorTertiaryBrush") is not SolidColorBrush pressed
            || app.TryFindResource("ApplicationBackgroundBrush") is not SolidColorBrush surface) return;

        var text = ReadableText(fill.Color);
        var hoverColor = Composite(hover, surface.Color);
        var pressedColor = Composite(pressed, surface.Color);
        // WPF-UI 4.2 uses the resting foreground on hover. Preserve it by
        // shifting an insufficient hover fill toward the readable side.
        if (Contrast(hoverColor, text.Color) < 4.5)
            hoverColor = Blend(fill.Color, text == Brushes.White ? Colors.Black : Colors.White, 0.1);

        resources[TextKey] = text;
        resources[HoverKey] = BrushFor(hoverColor);
        resources[PressedKey] = BrushFor(pressedColor);
        resources[PressedTextKey] = ReadableText(pressedColor);
    }

    private static SolidColorBrush ReadableText(Color background) =>
        Contrast(background, Colors.Black) >= Contrast(background, Colors.White) ? Brushes.Black : Brushes.White;

    private static SolidColorBrush BrushFor(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Color Composite(SolidColorBrush overlay, Color background) =>
        Blend(background, overlay.Color, overlay.Opacity * overlay.Color.A / 255.0);

    private static Color Blend(Color from, Color to, double fraction)
    {
        byte Mix(byte start, byte end) => (byte)Math.Round(start + (end - start) * fraction);
        return Color.FromRgb(Mix(from.R, to.R), Mix(from.G, to.G), Mix(from.B, to.B));
    }

    internal static double Contrast(Color first, Color second)
    {
        var a = Luminance(first);
        var b = Luminance(second);
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double Luminance(Color color)
    {
        double Linear(byte channel)
        {
            double srgb = channel / 255.0;
            return srgb <= 0.04045 ? srgb / 12.92 : Math.Pow((srgb + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
    }
}
