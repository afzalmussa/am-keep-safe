using System.Xml.Linq;
using AMKeepSafe.Tests.Support;

namespace AMKeepSafe.Tests.Repository;

/// <summary>
/// Accessibility: with a Windows contrast theme on, every colour comes from the theme. Reads the real
/// Theme/Colors.xaml and Theme/HighContrast.xaml, so a new brush can't be left in brand colours and a
/// text colour can't land on a background Windows doesn't pair it with.
/// </summary>
public class HighContrastThemeTests
{
    private static readonly XDocument Normal = XDocument.Parse(RepoFiles.Read("src", "AMKeepSafe", "Theme", "Colors.xaml"));
    private static readonly XDocument Contrast = XDocument.Parse(RepoFiles.Read("src", "AMKeepSafe", "Theme", "HighContrast.xaml"));

    // What each brush becomes in a contrast theme: the SystemColors brush name, without "Brush".
    private static readonly Dictionary<string, string> Mapped = Contrast.Root!.Elements()
        .Where(e => e.Name.LocalName == "Static")
        .ToDictionary(Key, e => e.Attribute("Member")!.Value.Replace("SystemColors.", "").Replace("Brush", ""));

    // Text on background pairs that a contrast theme is designed to keep readable.
    private static readonly HashSet<(string Text, string Background)> ReadablePairs =
    [
        ("WindowText", "Window"),
        ("GrayText", "Window"),
        ("HotTrack", "Window"),
        ("HighlightText", "Highlight"),
        ("Highlight", "HighlightText"),
        ("Window", "WindowText"),
    ];

    private static string Key(XElement e) => e.Attributes().First(a => a.Name.LocalName == "Key").Value;

    [Fact]
    public void Every_brush_has_a_contrast_theme_colour()
    {
        var brushes = Normal.Descendants().Where(e => e.Name.LocalName == "SolidColorBrush").Select(Key);
        var covered = Contrast.Root!.Elements().Where(e => e.Name.LocalName is "Static" or "SolidColorBrush").Select(Key).ToHashSet();

        Assert.All(brushes, key => Assert.True(covered.Contains(key), $"{key} has no colour in HighContrast.xaml"));
    }

    [Fact]
    public void Only_the_logo_tile_keeps_a_fixed_colour()
    {
        var fixedColours = Contrast.Root!.Elements().Where(e => e.Name.LocalName == "SolidColorBrush").Select(Key);

        Assert.Equal(["LogoTileBrush"], fixedColours);
    }

    [Theory]
    [InlineData("TextBrush", "LightBrush")]
    [InlineData("TextBrush", "SurfaceBrush")]
    [InlineData("TextBrush", "SubtleHoverBrush")]
    [InlineData("TextBrush", "WarningBackgroundBrush")]
    [InlineData("MutedTextBrush", "LightBrush")]
    [InlineData("MutedTextBrush", "SurfaceBrush")]
    [InlineData("LinkBrush", "SurfaceBrush")]
    [InlineData("LinkBrush", "LightBrush")]
    [InlineData("DisabledTextBrush", "DisabledBackgroundBrush")]
    [InlineData("DisabledTextBrush", "SurfaceBrush")]
    [InlineData("DarkBrush", "MintBrush")]
    [InlineData("DarkBrush", "MintHoverBrush")]
    [InlineData("DarkBrush", "MintPressedBrush")]
    [InlineData("MintBrush", "DarkBrush")]
    [InlineData("OnDarkTextBrush", "DarkBrush")]
    [InlineData("OnDarkTextBrush", "OnDarkHoverBrush")]
    [InlineData("OnDarkMutedTextBrush", "DarkBrush")]
    [InlineData("StatusGoodBrush", "SurfaceBrush")]
    [InlineData("StatusGoodBrush", "StatusGoodBackgroundBrush")]
    [InlineData("StatusAttentionBrush", "SurfaceBrush")]
    [InlineData("StatusAttentionBrush", "StatusAttentionBackgroundBrush")]
    [InlineData("StatusProblemBrush", "SurfaceBrush")]
    [InlineData("StatusProblemBrush", "StatusProblemBackgroundBrush")]
    [InlineData("StatusInfoBrush", "SurfaceBrush")]
    [InlineData("StatusInfoBrush", "StatusInfoBackgroundBrush")]
    [InlineData("StatusUnknownBrush", "SurfaceBrush")]
    [InlineData("StatusUnknownBrush", "StatusUnknownBackgroundBrush")]
    [InlineData("StatusSymbolBrush", "StatusGoodBrush")]
    [InlineData("StatusSymbolBrush", "StatusAttentionBrush")]
    [InlineData("StatusSymbolBrush", "StatusProblemBrush")]
    [InlineData("StatusSymbolBrush", "StatusInfoBrush")]
    [InlineData("StatusSymbolBrush", "StatusUnknownBrush")]
    public void Text_stays_on_a_background_the_contrast_theme_pairs_it_with(string text, string background)
    {
        var pair = (Mapped[text], Mapped[background]);

        Assert.True(ReadablePairs.Contains(pair), $"{text} on {background} becomes {pair.Item1} on {pair.Item2} in a contrast theme");
    }

    [Fact]
    public void The_contrast_colours_start_from_the_usual_file_so_fonts_still_work()
    {
        var merged = Contrast.Descendants().Where(e => e.Name.LocalName == "ResourceDictionary" && e.Attribute("Source") is not null);

        Assert.Contains(merged, e => e.Attribute("Source")!.Value == "/AMKeepSafe;component/Theme/Colors.xaml");
    }
}
