using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using SnapCraft.Interop;

namespace SnapCraft.Capture;

/// <summary>
/// DPI-aware screen capture via direct GDI BitBlt. All rectangles are in
/// PHYSICAL pixels of the virtual desktop (which may start at negative
/// coordinates on multi-monitor setups).
/// </summary>
public static class ScreenCaptureService
{
    public static Rect VirtualScreenBounds()
    {
        int x = NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN);
        int y = NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN);
        int w = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN);
        int h = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN);
        return new Rect(x, y, w, h);
    }

    /// <summary>Capture an arbitrary physical-pixel region of the desktop.</summary>
    public static BitmapSource CaptureRegion(Rect physical)
    {
        int w = Math.Max(1, (int)Math.Round(physical.Width));
        int h = Math.Max(1, (int)Math.Round(physical.Height));
        int x = (int)Math.Round(physical.X);
        int y = (int)Math.Round(physical.Y);

        // Direct BitBlt with SRCCOPY | CAPTUREBLT — the managed
        // Graphics.CopyFromScreen wrapper rejects the ORed value.
        IntPtr desktop = NativeMethods.GetDesktopWindow();
        IntPtr srcDC = NativeMethods.GetWindowDC(desktop);
        IntPtr destDC = NativeMethods.CreateCompatibleDC(srcDC);
        IntPtr hBmp = NativeMethods.CreateCompatibleBitmap(srcDC, w, h);
        IntPtr oldObj = NativeMethods.SelectObject(destDC, hBmp);
        try
        {
            NativeMethods.BitBlt(destDC, 0, 0, w, h, srcDC, x, y,
                NativeMethods.SRCCOPY | NativeMethods.CAPTUREBLT);
            var src = Imaging.CreateBitmapSourceFromHBitmap(
                hBmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            src.Freeze();
            return src;
        }
        finally
        {
            NativeMethods.SelectObject(destDC, oldObj);
            NativeMethods.DeleteObject(hBmp);
            NativeMethods.DeleteDC(destDC);
            NativeMethods.ReleaseDC(desktop, srcDC);
        }
    }

    public static BitmapSource CaptureVirtualScreen() => CaptureRegion(VirtualScreenBounds());
}
