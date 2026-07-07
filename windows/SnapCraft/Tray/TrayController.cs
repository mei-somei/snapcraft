using System.Drawing;
using WF = System.Windows.Forms;

namespace SnapCraft.Tray;

/// <summary>Owns the system-tray NotifyIcon and its context menu.</summary>
public sealed class TrayController : IDisposable
{
    private readonly AppController _app;
    private readonly WF.NotifyIcon _icon;
    private readonly WF.ContextMenuStrip _menu;

    private WF.ToolStripMenuItem _mFull = null!;
    private WF.ToolStripMenuItem _mRegion = null!;
    private WF.ToolStripMenuItem _mWindow = null!;
    private WF.ToolStripMenuItem _mPin = null!;

    public TrayController(AppController app)
    {
        _app = app;
        _menu = new WF.ContextMenuStrip();
        BuildMenu();

        _icon = new WF.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Visible = false,
            Text = "SnapCraft",
            ContextMenuStrip = _menu
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == WF.MouseButtons.Left)
                _menu.Show(WF.Cursor.Position);
        };
    }

    public void Show() { _icon.Visible = _app.Settings.ShowTrayIcon; Refresh(); }

    public void Refresh()
    {
        _icon.Visible = _app.Settings.ShowTrayIcon;
        _mFull.ShortcutKeyDisplayString = _app.Settings.FullscreenHotKey.Display();
        _mRegion.ShortcutKeyDisplayString = _app.Settings.RegionHotKey.Display();
        _mWindow.ShortcutKeyDisplayString = _app.Settings.WindowHotKey.Display();
        _mPin.ShortcutKeyDisplayString = _app.Settings.PinLastHotKey.Display();
    }

    private void BuildMenu()
    {
        _mFull = new WF.ToolStripMenuItem("Fullscreen", null, (_, _) => _app.TriggerFullscreen());
        _mRegion = new WF.ToolStripMenuItem("Selected Area", null, (_, _) => _app.TriggerRegion());
        _mWindow = new WF.ToolStripMenuItem("Window", null, (_, _) => _app.TriggerWindow());
        _mPin = new WF.ToolStripMenuItem("Pin Last", null, (_, _) => _app.TriggerPinLast());
        _menu.Items.Add(_mFull);
        _menu.Items.Add(_mRegion);
        _menu.Items.Add(_mWindow);
        _menu.Items.Add(_mPin);
        _menu.Items.Add(new WF.ToolStripSeparator());
        _menu.Items.Add(new WF.ToolStripMenuItem("Settings…", null, (_, _) => _app.OpenSettings()));
        _menu.Items.Add(new WF.ToolStripSeparator());
        _menu.Items.Add(new WF.ToolStripMenuItem("Quit SnapCraft", null, (_, _) => _app.Quit()));
    }

    /// <summary>Draws a small camera-viewfinder-ish 16x16 icon programmatically so we ship without an .ico file.</summary>
    private static Icon LoadTrayIcon()
    {
        using var bmp = new Bitmap(16, 16);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var body = new SolidBrush(System.Drawing.Color.FromArgb(255, 26, 24, 20));
            g.FillRectangle(body, new Rectangle(1, 4, 14, 10));
            using var lens = new SolidBrush(System.Drawing.Color.White);
            g.FillEllipse(lens, new Rectangle(5, 6, 6, 6));
            using var pupil = new SolidBrush(System.Drawing.Color.FromArgb(255, 216, 31, 13));
            g.FillEllipse(pupil, new Rectangle(6, 7, 4, 4));
            g.FillRectangle(body, new Rectangle(5, 3, 6, 2));
        }
        // Convert to icon.
        IntPtr h = bmp.GetHicon();
        var ico = (Icon)Icon.FromHandle(h).Clone();
        // Note: HICON leak is negligible for a single tray icon.
        return ico;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
