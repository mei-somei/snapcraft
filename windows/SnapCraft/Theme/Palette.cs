using System.Windows.Media;

namespace SnapCraft.Theme;

/// <summary>Design tokens mirroring the macOS app's warm, light-biased palette.</summary>
public static class Palette
{
    public static Color Hex(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    public static SolidColorBrush Brush(string hex) => new(Hex(hex));

    // Neutrals
    public static readonly Color Surface = Hex("#FFFFFF");
    public static readonly Color CanvasBackdrop = Hex("#EFECE5");
    public static readonly Color Text = Hex("#1A1814");
    public static readonly Color TextSecondary = Hex("#5C574E");
    public static readonly Color TextMuted = Hex("#8A857A");
    public static readonly Color TextFaint = Hex("#B4AFA3");
    public static readonly Color Border = Hex("#E3DFD6");
    public static readonly Color BorderStrong = Hex("#CFC9BC");
    public static readonly Color Fill = Hex("#F5F2EC");

    // Fixed annotation swatches offered in the contextual bar.
    public static readonly Color SwatchBlack = Hex("#1A1814");
    public static readonly Color SwatchGreen = Hex("#1D8A4F");
    public static readonly Color SwatchYellow = Hex("#F5B500");
    public static readonly Color SwatchWhite = Hex("#FFFFFF");

    public static readonly Color HighlighterYellow = Hex("#F5E000");

    public static IReadOnlyList<Color> Swatches => new[]
    {
        SwatchBlack, SwatchGreen, SwatchYellow, SwatchWhite
    };

    // Stroke width steps (image-space pixels).
    public const double StrokeThin = 3;
    public const double StrokeMedium = 6;
    public const double StrokeThick = 10;
}
