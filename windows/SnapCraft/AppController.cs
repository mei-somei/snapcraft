using System.Windows;
using System.Windows.Media.Imaging;
using SnapCraft.Capture;
using SnapCraft.Editor;
using SnapCraft.Export;
using SnapCraft.Models;
using SnapCraft.Settings;
using SnapCraft.Tray;

namespace SnapCraft;

/// <summary>Root coordinator: settings, tray, hot keys, capture orchestration.</summary>
public sealed class AppController : IDisposable
{
    public AppSettings Settings { get; private set; }
    private readonly HotKeyManager _hotKeys = new();
    private readonly TrayController _tray;

    private CapturedImage? _lastCapture;
    private BitmapSource? _lastComposited;
    private SettingsWindow? _settingsWindow;
    private CapturePreviewOverlay? _activePreview;

    public AppController()
    {
        Settings = AppSettings.Load();
        _tray = new TrayController(this);
    }

    public void Start()
    {
        _tray.Show();
        RegisterHotKeys();
    }

    public void RegisterHotKeys()
    {
        _hotKeys.UnregisterAll();
        _hotKeys.Register(Settings.FullscreenHotKey, TriggerFullscreen);
        _hotKeys.Register(Settings.RegionHotKey, TriggerRegion);
        _hotKeys.Register(Settings.WindowHotKey, TriggerWindow);
        _hotKeys.Register(Settings.PinLastHotKey, TriggerPinLast);
    }

    // ---- Capture triggers ----
    public void TriggerFullscreen()
    {
        var screen = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position);
        var phys = new Rect(screen.Bounds.X, screen.Bounds.Y, screen.Bounds.Width, screen.Bounds.Height);
        var image = ScreenCaptureService.CaptureRegion(phys);
        var cap = new CapturedImage { Image = image, ScreenBounds = phys, InPlace = false };
        AfterCapture(cap);
    }

    public void TriggerRegion()
    {
        var cap = RegionSelectionOverlay.Select(windowMode: false, Settings.Accent);
        if (cap != null) AfterCapture(cap);
    }

    public void TriggerWindow()
    {
        var cap = RegionSelectionOverlay.Select(windowMode: true, Settings.Accent);
        if (cap != null) AfterCapture(cap);
    }

    public void TriggerPinLast()
    {
        if (_lastCapture == null) return;
        var img = _lastComposited ?? _lastCapture.Image;
        new PinWindow(_lastCapture, img).Show();
    }

    private void AfterCapture(CapturedImage cap)
    {
        _lastCapture = cap;
        _lastComposited = cap.Image; // no annotations yet

        if (Settings.PlayCaptureSound)
        {
            try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
        }

        if (Settings.CopyToClipboard)
        {
            try { Clipboard.SetImage(cap.Image); } catch { /* clipboard can transiently fail */ }
        }

        // Replace any still-visible preview from a previous capture.
        _activePreview?.DismissImmediately();

        var preview = new CapturePreviewOverlay(cap.Image, () => OpenEditor(cap));
        _activePreview = preview;
        preview.Closed += (_, _) => { if (ReferenceEquals(_activePreview, preview)) _activePreview = null; };
        preview.Show();
    }

    private void OpenEditor(CapturedImage cap)
    {
        var editor = new EditorWindow(cap, Settings);
        editor.PinRequested += (c, composited) => { _lastCapture = c; _lastComposited = composited; };
        editor.Show();
        editor.Activate();
    }

    // ---- Settings / About ----
    public void OpenSettings()
    {
        if (_settingsWindow != null) { _settingsWindow.Activate(); return; }
        _settingsWindow = new SettingsWindow(this);
        _settingsWindow.Closed += (_, _) => { _settingsWindow = null; RegisterHotKeys(); Settings.Save(); _tray.Refresh(); };
        _settingsWindow.Show();
    }

    public void Quit()
    {
        Application.Current.Shutdown();
    }

    public void Dispose()
    {
        _hotKeys.Dispose();
        _tray.Dispose();
        Settings.Save();
    }

    private static double SystemDpiScale()
    {
        using var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
        return g.DpiX / 96.0;
    }
}
