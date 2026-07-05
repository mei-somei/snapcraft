using System.Windows;
using System.Windows.Media.Imaging;

namespace SnapCraft.Models;

/// <summary>A captured bitmap plus the physical screen region it came from.</summary>
public sealed class CapturedImage
{
    public required BitmapSource Image { get; init; }

    /// <summary>Physical-pixel screen rectangle the capture came from.</summary>
    public Rect ScreenBounds { get; init; }

    /// <summary>When true the editor opens as an in-place overlay at ScreenBounds.</summary>
    public bool InPlace { get; init; }

    public int PixelWidth => Image.PixelWidth;
    public int PixelHeight => Image.PixelHeight;
}
