using System.Windows.Media;

namespace SnapCraft.Models;

public enum Accent
{
    SignalRed,
    Blue,
    NearBlack,
    Orange
}

public static class AccentPalette
{
    public static Color Color(Accent a) => a switch
    {
        Accent.SignalRed => FromHex("#D81F0D"),
        Accent.Blue => FromHex("#1D4ED8"),
        Accent.NearBlack => FromHex("#1A1814"),
        Accent.Orange => FromHex("#FF5A1F"),
        _ => FromHex("#D81F0D")
    };

    public static string Title(Accent a) => a switch
    {
        Accent.SignalRed => "Signal Red",
        Accent.Blue => "Blue",
        Accent.NearBlack => "Near Black",
        Accent.Orange => "Orange",
        _ => "Signal Red"
    };

    public static IEnumerable<Accent> All =>
        new[] { Accent.SignalRed, Accent.Blue, Accent.NearBlack, Accent.Orange };

    public static Color FromHex(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}
