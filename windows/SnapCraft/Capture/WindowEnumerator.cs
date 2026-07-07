using System.Runtime.InteropServices;
using System.Windows;
using SnapCraft.Interop;

namespace SnapCraft.Capture;

public sealed record CapturableWindow(IntPtr Handle, System.Windows.Rect PhysicalBounds);

/// <summary>Enumerates visible top-level windows and their physical frame bounds.</summary>
public static class WindowEnumerator
{
    public static List<CapturableWindow> Enumerate(System.Windows.Rect virtualScreen)
    {
        var list = new List<CapturableWindow>();
        NativeMethods.EnumWindows((hWnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hWnd)) return true;
            if (NativeMethods.GetWindowTextLength(hWnd) == 0) return true;

            if (NativeMethods.DwmGetWindowAttribute(hWnd, NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
                    out NativeMethods.RECT r, Marshal.SizeOf<NativeMethods.RECT>()) != 0)
            {
                if (!NativeMethods.GetWindowRect(hWnd, out r)) return true;
            }

            var bounds = new System.Windows.Rect(r.Left, r.Top, r.Width, r.Height);
            if (bounds.Width < 8 || bounds.Height < 8) return true;
            bounds.Intersect(virtualScreen);
            if (bounds.IsEmpty || bounds.Width < 8 || bounds.Height < 8) return true;

            list.Add(new CapturableWindow(hWnd, bounds));
            return true;
        }, IntPtr.Zero);

        return list;
    }

    /// <summary>Topmost window (in z-order) containing the given physical point.</summary>
    public static CapturableWindow? WindowAt(System.Windows.Point physical, List<CapturableWindow> windows)
    {
        // EnumWindows returns front-to-back, so first match is topmost.
        foreach (var w in windows)
            if (w.PhysicalBounds.Contains(physical)) return w;
        return null;
    }
}
