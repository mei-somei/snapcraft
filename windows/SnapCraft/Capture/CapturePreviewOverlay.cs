using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SnapCraft.Capture;

/// <summary>
/// Picture-in-picture-style preview shown briefly after each capture.
/// Not a toast/notification — a real always-on-top thumbnail of the actual
/// captured pixels. Click to open the editor; times out silently otherwise.
/// </summary>
public sealed class CapturePreviewOverlay : Window
{
    private const double MaxThumbDim = 240;
    private const double LifetimeSeconds = 5;
    private const double EdgeMargin = 20;

    private readonly DispatcherTimer _timer;
    private readonly Action _onClicked;
    private bool _dismissed;

    public CapturePreviewOverlay(BitmapSource image, Action onClicked)
    {
        _onClicked = onClicked;

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        Focusable = false;
        ShowActivated = false; // don't steal focus from whatever app the user is in

        // Compute thumbnail dimensions, preserving aspect ratio.
        double aspect = (double)image.PixelWidth / Math.Max(1, image.PixelHeight);
        double thumbW, thumbH;
        if (aspect >= 1) { thumbW = MaxThumbDim; thumbH = MaxThumbDim / aspect; }
        else { thumbH = MaxThumbDim; thumbW = MaxThumbDim * aspect; }

        // Frame padding so the drop shadow isn't clipped by the window edge.
        const double pad = 12;
        Width = thumbW + pad * 2;
        Height = thumbH + pad * 2;

        // Bottom-right of the primary work area (in WPF DIU).
        var wa = SystemParameters.WorkArea;
        Left = wa.Right - Width - EdgeMargin;
        Top = wa.Bottom - Height - EdgeMargin;

        var thumb = new Image
        {
            Source = image,
            Stretch = Stretch.Uniform
        };
        RenderOptions.SetBitmapScalingMode(thumb, BitmapScalingMode.HighQuality);

        var frame = new Border
        {
            Width = thumbW,
            Height = thumbH,
            CornerRadius = new CornerRadius(8),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x18, 0x14)),
            Child = thumb,
            Margin = new Thickness(pad),
            Effect = new DropShadowEffect
            {
                BlurRadius = 22,
                ShadowDepth = 4,
                Direction = 270,
                Opacity = 0.42,
                Color = Colors.Black
            },
            ClipToBounds = true,
            Cursor = Cursors.Hand
        };
        Content = frame;

        MouseLeftButtonDown += (_, _) => Dismiss(clicked: true);

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(LifetimeSeconds) };
        _timer.Tick += (_, _) => Dismiss(clicked: false);
    }

    /// <summary>Show the overlay and start its lifetime timer.</summary>
    public new void Show()
    {
        base.Show();
        _timer.Start();
    }

    /// <summary>Close without invoking the click callback (used when replaced by a newer capture).</summary>
    public void DismissImmediately() => Dismiss(clicked: false);

    private void Dismiss(bool clicked)
    {
        if (_dismissed) return;
        _dismissed = true;
        _timer.Stop();
        Close();
        if (clicked) _onClicked();
    }
}
