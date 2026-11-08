using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media.Animation;

namespace NetworkProfileManager.Helpers;

// Only decorate an already visible state. The base opacity and input never change.
public static class MotionCue
{
    private static readonly Dictionary<UIElement, AnimationClock> Playing = new();

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.RegisterAttached(
        "IsActive", typeof(bool), typeof(MotionCue), new PropertyMetadata(false, OnIsActiveChanged));

    static MotionCue() => SystemParameters.StaticPropertyChanged += OnPreferenceChanged;

    public static bool GetIsActive(UIElement element) => (bool)element.GetValue(IsActiveProperty);
    public static void SetIsActive(UIElement element, bool value) => element.SetValue(IsActiveProperty, value);

    private static void OnIsActiveChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var cue = (UIElement)sender;
        if ((bool)e.NewValue) Play(cue);
        else Stop(cue);
    }

    private static bool IsEnabled => SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast;

    internal static void Play(UIElement cue) => Play(cue, IsEnabled);

    internal static void Play(UIElement cue, bool enabled)
    {
        Stop(cue);
        if (!enabled || cue is FrameworkElement { IsLoaded: false }) return;
        var animation = new DoubleAnimation(0.65, 1, TimeSpan.FromMilliseconds(120))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            FillBehavior = FillBehavior.Stop
        };
        var clock = animation.CreateClock();
        Playing.Add(cue, clock);
        clock.Completed += (_, _) =>
        {
            if (Playing.TryGetValue(cue, out var current) && ReferenceEquals(current, clock)) Stop(cue);
        };
        if (cue is FrameworkElement element) element.Unloaded += OnUnloaded;
        cue.ApplyAnimationClock(UIElement.OpacityProperty, clock);
    }

    private static void OnUnloaded(object sender, RoutedEventArgs e) => Stop((UIElement)sender);

    private static void Stop(UIElement cue)
    {
        if (!Playing.Remove(cue)) return;
        if (cue is FrameworkElement element) element.Unloaded -= OnUnloaded;
        cue.ApplyAnimationClock(UIElement.OpacityProperty, null);
    }

    private static void OnPreferenceChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(SystemParameters.ClientAreaAnimation) or nameof(SystemParameters.HighContrast))) return;
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null) return;
        if (dispatcher.CheckAccess()) StopIfDisabled();
        else dispatcher.InvokeAsync(StopIfDisabled);
    }

    private static void StopIfDisabled()
    {
        if (IsEnabled) return;
        foreach (var cue in new List<UIElement>(Playing.Keys)) Stop(cue);
    }
}
