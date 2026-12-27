using System.Windows;

namespace AMKeepSafe;

/// <summary>
/// Follows Windows' contrast themes (Settings, Accessibility, Contrast themes). The app's own
/// colours are in Theme/Colors.xaml; Theme/HighContrast.xaml swaps every one of them for the
/// contrast theme's colours. The swap has to happen before any window or style uses a colour,
/// so it runs once at startup. A theme turned on while the app is open takes effect next time.
/// </summary>
public static class AppTheme
{
    public static readonly Uri Colours = new("/AMKeepSafe;component/Theme/Colors.xaml", UriKind.Relative);

    public static readonly Uri HighContrastColours = new("/AMKeepSafe;component/Theme/HighContrast.xaml", UriKind.Relative);

    /// <summary>
    /// Replaces Colors.xaml with HighContrast.xaml wherever it's merged in. Returns false if it
    /// wasn't found, which would mean the theme files have moved.
    /// </summary>
    public static bool UseHighContrast(ResourceDictionary resources)
    {
        var replaced = false;
        var merged = resources.MergedDictionaries;
        for (var i = 0; i < merged.Count; i++)
        {
            if (IsColours(merged[i]))
            {
                merged[i] = new ResourceDictionary { Source = HighContrastColours };
                replaced = true;
            }
            else
            {
                replaced |= UseHighContrast(merged[i]);
            }
        }

        return replaced;
    }

    /// <summary>Calls back when a contrast theme is turned on or off while the app is open.</summary>
    public static void WatchForChanges(Action<bool> changed)
    {
        SystemParameters.StaticPropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SystemParameters.HighContrast))
            {
                changed(SystemParameters.HighContrast);
            }
        };
    }

    private static bool IsColours(ResourceDictionary dictionary) =>
        dictionary.Source is { } source
        && source.OriginalString.EndsWith("Theme/Colors.xaml", StringComparison.OrdinalIgnoreCase);
}
