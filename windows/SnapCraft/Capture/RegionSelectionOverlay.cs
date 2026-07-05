using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapCraft.Models;

namespace SnapCraft.Capture;

/// <summary>
/// Fullscreen frozen-screenshot overlay for region and window capture.
/// Because it displays a frozen screenshot and crops from it, results are WYSIWYG
/// and independent of per-monitor DPI quirks.
/// </summary>
public sealed class RegionSelectionOverlay : Window
{
    private readonly BitmapSource _screenshot;
    private readonly Rect _virtualScreen; // physical
    private readonly bool _windowMode;
    private readonly Image _image;
    private readonly SelectionOverlayElement _overlay;
    private readonly List<CapturableWindow> _windows;

    private Point _dragStart;
    private bool _dragging;
    private Rect? _elementSelection;
    private CapturableWindow? _hoverWindow;

    public CapturedImage? Result { get; private set; }

    private RegionSelectionOverlay(BitmapSource screenshot, Rect virtualScreen, bool windowMode, Accent accent)
    {
        _screenshot = screenshot;
        _virtualScreen = virtualScreen;
        _windowMode = windowMode;
        _windows = windowMode ? WindowEnumerator.Enumerate(virtualScreen) : new();

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        Topmost = true;
        Cursor = Cursors.Cross;

        // Position to cover the virtual screen (DIU via system DPI).
        double scale = SystemDpiScale();
        Left = virtualScreen.X / scale;
        Top = virtualScreen.Y / scale;
        Width = virtualScreen.Width / scale;
        Height = virtualScreen.Height / scale;

        _image = new Image { Source = screenshot, Stretch = Stretch.Fill };
        _overlay = new SelectionOverlayElement();
        _overlay.SetAccent(AccentPalette.Color(accent));

        var grid = new Grid();
        grid.Children.Add(_image);
        grid.Children.Add(_overlay);
        Content = grid;

        MouseLeftButtonDown += OnDown;
        MouseMove += OnMove;
        MouseLeftButtonUp += OnUp;
        KeyDown += OnKey;
        Loaded += (_, _) => { Activate(); Focus(); if (_windowMode) _overlay.Update(null, "Click a window · Esc to cancel"); };
    }

    public static CapturedImage? Select(bool windowMode, Accent accent)
    {
        var vs = ScreenCaptureService.VirtualScreenBounds();
        var shot = ScreenCaptureService.CaptureVirtualScreen();
        var overlay = new RegionSelectionOverlay(shot, vs, windowMode, accent);
        overlay.ShowDialog();
        return overlay.Result;
    }

    // ---- element-space <-> screenshot-pixel mapping ----
    private double ScaleX => _screenshot.PixelWidth / _overlay.ActualWidth;
    private double ScaleY => _screenshot.PixelHeight / _overlay.ActualHeight;

    private Rect ElementToScreenshot(Rect r) =>
        new(r.X * ScaleX, r.Y * ScaleY, r.Width * ScaleX, r.Height * ScaleY);

    private Rect ScreenshotToElement(Rect r) =>
        new(r.X / ScaleX, r.Y / ScaleY, r.Width / ScaleX, r.Height / ScaleY);

    private void OnDown(object s, MouseButtonEventArgs e)
    {
        if (_windowMode)
        {
            ConfirmWindow();
            return;
        }
        _dragging = true;
        _dragStart = e.GetPosition(_overlay);
        CaptureMouse();
    }

    private void OnMove(object s, MouseEventArgs e)
    {
        var p = e.GetPosition(_overlay);
        if (_windowMode)
        {
            var phys = new Point(_virtualScreen.X + p.X * ScaleX, _virtualScreen.Y + p.Y * ScaleY);
            _hoverWindow = WindowEnumerator.WindowAt(phys, _windows);
            if (_hoverWindow is { } w)
            {
                var elem = ScreenshotToElement(new Rect(
                    w.PhysicalBounds.X - _virtualScreen.X, w.PhysicalBounds.Y - _virtualScreen.Y,
                    w.PhysicalBounds.Width, w.PhysicalBounds.Height));
                _elementSelection = elem;
                _overlay.Update(elem, $"{(int)w.PhysicalBounds.Width} × {(int)w.PhysicalBounds.Height}");
            }
            else _overlay.Update(null, "Click a window · Esc to cancel");
            return;
        }

        if (!_dragging) return;
        var rect = new Rect(_dragStart, p);
        _elementSelection = rect;
        var ss = ElementToScreenshot(rect);
        _overlay.Update(rect, $"{(int)ss.Width} × {(int)ss.Height}");
    }

    private void OnUp(object s, MouseButtonEventArgs e)
    {
        if (_windowMode) return;
        _dragging = false;
        ReleaseMouseCapture();
        if (_elementSelection is { } r && r.Width > 3 && r.Height > 3)
            Confirm(ElementToScreenshot(r));
        else
            Cancel();
    }

    private void OnKey(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Cancel();
    }

    private void ConfirmWindow()
    {
        if (_hoverWindow is { } w)
        {
            var ss = new Rect(
                w.PhysicalBounds.X - _virtualScreen.X, w.PhysicalBounds.Y - _virtualScreen.Y,
                w.PhysicalBounds.Width, w.PhysicalBounds.Height);
            Confirm(ss);
        }
        else Cancel();
    }

    private void Confirm(Rect screenshotPixels)
    {
        var crop = CropScreenshot(screenshotPixels, out var physical);
        if (crop != null)
        {
            Result = new CapturedImage
            {
                Image = crop,
                ScreenBounds = physical,
                InPlace = !_windowMode // region captures re-open in place
            };
        }
        Close();
    }

    private void Cancel() { Result = null; Close(); }

    private BitmapSource? CropScreenshot(Rect ssPixels, out Rect physical)
    {
        int x = Math.Clamp((int)ssPixels.X, 0, _screenshot.PixelWidth - 1);
        int y = Math.Clamp((int)ssPixels.Y, 0, _screenshot.PixelHeight - 1);
        int w = Math.Clamp((int)ssPixels.Width, 1, _screenshot.PixelWidth - x);
        int h = Math.Clamp((int)ssPixels.Height, 1, _screenshot.PixelHeight - y);
        physical = new Rect(_virtualScreen.X + x, _virtualScreen.Y + y, w, h);
        try
        {
            var crop = new CroppedBitmap(_screenshot, new Int32Rect(x, y, w, h));
            crop.Freeze();
            return crop;
        }
        catch { return null; }
    }

    private static double SystemDpiScale()
    {
        using var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
        return g.DpiX / 96.0;
    }
}
