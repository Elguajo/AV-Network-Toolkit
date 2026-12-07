using System;
using System.Globalization;
using System.Windows.Data;
using NetworkProfileManager.Helpers;

namespace NetworkProfileManager.Converters;

/// <summary>Second line of an open project in the Projects sidebar: "4 profiles · 2 devices" (ADR-087).</summary>
public sealed class ProjectSidebarSummaryConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        int profiles = values.Length > 0 && values[0] is int p ? p : 0;
        int devices = values.Length > 1 && values[1] is int d ? d : 0;
        return Summary(profiles, devices);
    }

    internal static string Summary(int profiles, int devices) => Loc.Format("Projects.Summary",
        profiles == 1 ? Loc.Get("Projects.Profiles1") : Loc.Format("Projects.ProfilesN", profiles),
        devices == 1 ? Loc.Get("Projects.Devices1") : Loc.Format("Projects.DevicesN", devices));

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
