using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media.Imaging;
using SnapCraft.Models;

namespace SnapCraft.Editor;

/// <summary>Editor state: image, annotations, tool selection, style, undo/redo, zoom.</summary>
public sealed class EditorViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action? AnnotationsChanged;
    public event Action<string>? StatusMessage;

    private BitmapSource _image;
    public BitmapSource Image
    {
        get => _image;
        set { _image = value; Raise(); AnnotationsChanged?.Invoke(); }
    }

    public Rect ScreenBounds { get; set; }
    public bool InPlace { get; set; }

    public List<Annotation> Annotations { get; private set; } = new();

    /// <summary>Snapshot of everything that can change via undo/redo.</summary>
    private readonly record struct Snapshot(
        BitmapSource Image, Rect ScreenBounds, List<Annotation> Annotations);

    private readonly Stack<Snapshot> _undo = new();
    private readonly Stack<Snapshot> _redo = new();

    private Snapshot Capture() =>
        new(Image, ScreenBounds, Annotations.Select(a => a.Clone()).ToList());

    private Tool _currentTool = Tool.Arrow;
    public Tool CurrentTool
    {
        get => _currentTool;
        set { if (_currentTool != value) { _currentTool = value; Raise(); SelectedAnnotation = null; } }
    }

    private Color _currentColor;
    public Color CurrentColor
    {
        get => _currentColor;
        set { _currentColor = value; Raise(); }
    }

    private double _strokeWidth = Theme.Palette.StrokeMedium;
    public double StrokeWidth
    {
        get => _strokeWidth;
        set { _strokeWidth = value; Raise(); }
    }

    private double _zoom = 0.9;
    public double Zoom
    {
        get => _zoom;
        set { _zoom = Math.Clamp(value, 0.1, 6.0); Raise(); }
    }

    private bool _showGrid = true;
    public bool ShowGrid { get => _showGrid; set { _showGrid = value; Raise(); AnnotationsChanged?.Invoke(); } }

    private Annotation? _selected;
    public Annotation? SelectedAnnotation
    {
        get => _selected;
        set { _selected = value; Raise(); AnnotationsChanged?.Invoke(); }
    }

    public Accent Accent { get; set; }

    // Auto-numbering for NumberedStep annotations.
    public int NextStepNumber() =>
        Annotations.OfType<NumberedStepAnnotation>().Select(n => n.Number).DefaultIfEmpty(0).Max() + 1;

    public EditorViewModel(CapturedImage captured, AppSettings settings)
    {
        _image = captured.Image;
        ScreenBounds = captured.ScreenBounds;
        InPlace = captured.InPlace;
        Accent = settings.Accent;
        _currentColor = AccentPalette.Color(settings.Accent);
    }

    // ---- Mutation with undo checkpoint ----
    public void PushCheckpoint()
    {
        _undo.Push(Capture());
        _redo.Clear();
    }

    public void Add(Annotation a)
    {
        PushCheckpoint();
        Annotations.Add(a);
        AnnotationsChanged?.Invoke();
    }

    /// <summary>Change the selected annotation's color (with undo checkpoint).</summary>
    public void ApplyColorToSelection(Color c)
    {
        if (_selected is null) return;
        PushCheckpoint();
        _selected.Color = c;
        AnnotationsChanged?.Invoke();
    }

    /// <summary>Change the selected annotation's stroke width (with undo checkpoint).</summary>
    public void ApplyStrokeToSelection(double w)
    {
        if (_selected is null) return;
        PushCheckpoint();
        _selected.StrokeWidth = w;
        AnnotationsChanged?.Invoke();
    }

    public void DeleteSelected()
    {
        if (_selected is null) return;
        PushCheckpoint();
        Annotations.Remove(_selected);
        _selected = null;
        AnnotationsChanged?.Invoke();
        Raise(nameof(SelectedAnnotation));
    }

    public void Undo()
    {
        if (_undo.Count == 0) return;
        _redo.Push(Capture());
        Restore(_undo.Pop());
    }

    public void Redo()
    {
        if (_redo.Count == 0) return;
        _undo.Push(Capture());
        Restore(_redo.Pop());
    }

    private void Restore(Snapshot s)
    {
        bool imageChanged = !ReferenceEquals(_image, s.Image);
        _image = s.Image;
        ScreenBounds = s.ScreenBounds;
        Annotations = s.Annotations;
        _selected = null;
        if (imageChanged) Raise(nameof(Image));
        AnnotationsChanged?.Invoke();
        Raise(nameof(SelectedAnnotation));
    }

    /// <summary>Crop the source image to <paramref name="cropRect"/> (image-space) and translate annotations.</summary>
    public void ApplyCrop(Rect cropRect)
    {
        var clamped = Rect.Intersect(cropRect, new Rect(0, 0, Image.PixelWidth, Image.PixelHeight));
        if (clamped.Width < 4 || clamped.Height < 4) return;
        PushCheckpoint();
        int x = (int)clamped.X, y = (int)clamped.Y, w = (int)clamped.Width, h = (int)clamped.Height;
        var crop = new CroppedBitmap(Image, new Int32Rect(x, y, w, h));
        crop.Freeze();
        Image = crop;
        var delta = new Vector(-x, -y);
        foreach (var a in Annotations) a.Translate(delta);
        ScreenBounds = new Rect(ScreenBounds.X + x, ScreenBounds.Y + y, w, h);
        AnnotationsChanged?.Invoke();
    }

    public void Status(string message) => StatusMessage?.Invoke(message);

    private void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
