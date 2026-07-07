using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using SnapCraft.Models;

namespace SnapCraft.Export;

/// <summary>Always-on-top, borderless, draggable floating image (SnapCraft "Pin to screen").</summary>
public sealed class PinWindow : Window
{
    private readonly Border _closeBtn;

    public PinWindow(CapturedImage captured, BitmapSource composited)
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;

        double scale = SystemDpiScale();
        // Display at physical 1:1 -> DIU size.
        Width = composited.PixelWidth / scale + 24;   // + shadow padding
        Height = composited.PixelHeight / scale + 24;
        Left = (captured.ScreenBounds.X / scale) - 12;
        Top = (captured.ScreenBounds.Y / scale) - 12;

        var image = new Image
        {
            Source = composited,
            Stretch = Stretch.Fill,
            SnapsToDevicePixels = true
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

        var frame = new Border
        {
            CornerRadius = new CornerRadius(6),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            Background = Brushes.Transparent,
            Child = image,
            Margin = new Thickness(12),
            Effect = new DropShadowEffect
            {
                BlurRadius = 18,
                ShadowDepth = 3,
                Direction = 270,
                Opacity = 0.32,
                Color = Colors.Black
            },
            ClipToBounds = true
        };

        _closeBtn = new Border
        {
            Width = 22, Height = 22,
            CornerRadius = new CornerRadius(11),
            Background = new SolidColorBrush(Color.FromArgb(0xB0, 0x1A, 0x18, 0x14)),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 6, 6, 0),
            Cursor = Cursors.Hand,
            Opacity = 0,
            Child = new TextBlock
            {
                Text = "×",
                Foreground = Brushes.White,
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -2, 0, 0)
            }
        };
        _closeBtn.MouseLeftButtonDown += (_, e) => { e.Handled = true; Close(); };

        var grid = new Grid();
        grid.Children.Add(frame);
        grid.Children.Add(_closeBtn);
        Content = grid;

        MouseEnter += (_, _) => _closeBtn.Opacity = 1;
        MouseLeave += (_, _) => _closeBtn.Opacity = 0;
        MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    private static double SystemDpiScale()
    {
        using var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
        return g.DpiX / 96.0;
    }
}
