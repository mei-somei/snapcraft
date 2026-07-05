using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapCraft.Capture;
using SnapCraft.Models;

namespace SnapCraft.Editor;

/// <summary>
/// Canvas that displays the captured image + annotations in image-space coordinates.
/// LayoutTransform applies zoom; mouse coordinates arrive pre-transform (image px).
/// </summary>
public sealed class AnnotationCanvas : Canvas
{
    public EditorViewModel Vm { get; }
    public event Action<string>? Status;

    private Annotation? _drafting;   // annotation currently being drawn
    private bool _dragging;
    private Point _lastPoint;
    private int _resizeHandle = -1;
    private Rect? _marquee;          // for crop / OCR dashed rectangle
    private TextBox? _editor;        // inline text editor overlay
    private Annotation? _pendingText; // Text/Tooltip being typed — not yet in Vm
    private DrawingBrush? _gridBrush; // cached tiled dot grid

    public AnnotationCanvas(EditorViewModel vm)
    {
        Vm = vm;
        Background = new SolidColorBrush(Color.FromRgb(0xEF, 0xEC, 0xE5));
        SnapsToDevicePixels = true;
        Focusable = true;
        Sync();

        Vm.AnnotationsChanged += InvalidateVisual;
        Vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(EditorViewModel.Zoom) or nameof(EditorViewModel.CurrentTool)
                or nameof(EditorViewModel.Image) or nameof(EditorViewModel.ShowGrid))
            {
                if (e.PropertyName == nameof(EditorViewModel.Zoom))
                    LayoutTransform = new ScaleTransform(Vm.Zoom, Vm.Zoom);
                if (e.PropertyName == nameof(EditorViewModel.Image))
                    Sync();
                UpdateCursor();
                InvalidateMeasure();
                InvalidateVisual();
            }
        };
        UpdateCursor();
        LayoutTransform = new ScaleTransform(Vm.Zoom, Vm.Zoom);
        MouseLeftButtonDown += OnDown;
        MouseMove += OnMove;
        MouseLeftButtonUp += OnUp;
    }

    private void Sync()
    {
        Width = Vm.Image.PixelWidth;
        Height = Vm.Image.PixelHeight;
        _gridBrush = null; // image changed -> rebuild grid on next render
    }

    private DrawingBrush BuildGridBrush()
    {
        const double step = 26;
        var dotFill = new SolidColorBrush(Color.FromArgb(0x30, 0x1A, 0x18, 0x14));
        dotFill.Freeze();
        var geo = new EllipseGeometry(new Point(step / 2, step / 2), 1, 1);
        geo.Freeze();
        var drawing = new GeometryDrawing(dotFill, null, geo);
        drawing.Freeze();
        var brush = new DrawingBrush(drawing)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, step, step),
            ViewportUnits = BrushMappingMode.Absolute,
            Stretch = Stretch.None
        };
        brush.Freeze();
        return brush;
    }

    protected override Size MeasureOverride(Size constraint)
    {
        base.MeasureOverride(constraint);
        return new Size(Vm.Image.PixelWidth, Vm.Image.PixelHeight);
    }

    private void UpdateCursor()
    {
        Cursor = Vm.CurrentTool switch
        {
            Tool.Select => Cursors.Arrow,
            Tool.Text or Tool.Tooltip or Tool.NumberedStep => Cursors.IBeam,
            _ => Cursors.Cross
        };
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        // Image at 1:1 image-space pixels.
        dc.DrawImage(Vm.Image, new Rect(0, 0, Vm.Image.PixelWidth, Vm.Image.PixelHeight));

        // Dot grid overlay — one tiled brush fill, cached.
        if (Vm.ShowGrid)
        {
            _gridBrush ??= BuildGridBrush();
            dc.DrawRectangle(_gridBrush, null, new Rect(0, 0, Vm.Image.PixelWidth, Vm.Image.PixelHeight));
        }

        // Annotations.
        var ctx = new RenderContext
        {
            Dc = dc,
            SourceImage = Vm.Image,
            PixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip
        };
        foreach (var a in Vm.Annotations) a.Render(ctx);
        _drafting?.Render(ctx);
        _pendingText?.Render(ctx);

        // Marquee (crop / OCR).
        if (_marquee is { } m && m.Width > 1 && m.Height > 1)
        {
            var accent = AccentPalette.Color(Vm.Accent);
            var pen = new Pen(new SolidColorBrush(accent), 1.5 / Math.Max(0.1, Vm.Zoom))
            { DashStyle = new DashStyle(new[] { 4d, 3d }, 0) };
            dc.DrawRectangle(null, pen, m);
        }

        // Selection handles.
        if (Vm.SelectedAnnotation is { } sel && Vm.CurrentTool == Tool.Select)
        {
            var accent = AccentPalette.Color(Vm.Accent);
            var boundsPen = new Pen(new SolidColorBrush(accent), 1.0 / Math.Max(0.1, Vm.Zoom))
            { DashStyle = new DashStyle(new[] { 3d, 3d }, 0) };
            dc.DrawRectangle(null, boundsPen, sel.Bounds);

            double hs = 7.0 / Math.Max(0.1, Vm.Zoom);
            var fill = new SolidColorBrush(Colors.White);
            var stroke = new Pen(new SolidColorBrush(accent), 1.5 / Math.Max(0.1, Vm.Zoom));
            foreach (var h in sel.Handles)
                dc.DrawRectangle(fill, stroke, new Rect(h.X - hs, h.Y - hs, hs * 2, hs * 2));
        }
    }

    // ---- Mouse ----
    private void OnDown(object s, MouseButtonEventArgs e)
    {
        Focus();
        var p = e.GetPosition(this);
        double tol = 6.0 / Math.Max(0.1, Vm.Zoom);

        // Double-click a Text / Tooltip in Select mode -> re-enter inline editor.
        if (e.ClickCount == 2 && Vm.CurrentTool == Tool.Select)
        {
            for (int i = Vm.Annotations.Count - 1; i >= 0; i--)
            {
                var ann = Vm.Annotations[i];
                if ((ann is TextAnnotation || ann is TooltipAnnotation) && ann.HitTest(p, tol))
                {
                    Vm.SelectedAnnotation = ann;
                    BeginTextEdit(ann);
                    return;
                }
            }
        }

        CommitTextEdit();

        switch (Vm.CurrentTool)
        {
            case Tool.Select:
                if (Vm.SelectedAnnotation is { } cur)
                {
                    // handle grab?
                    for (int i = 0; i < cur.Handles.Count; i++)
                    {
                        var h = cur.Handles[i];
                        if ((p - h).Length <= 10.0 / Math.Max(0.1, Vm.Zoom))
                        {
                            _resizeHandle = i;
                            _dragging = true;
                            _lastPoint = p;
                            Vm.PushCheckpoint();
                            CaptureMouse();
                            return;
                        }
                    }
                }
                // hit test (topmost first)
                for (int i = Vm.Annotations.Count - 1; i >= 0; i--)
                {
                    if (Vm.Annotations[i].HitTest(p, tol))
                    {
                        Vm.SelectedAnnotation = Vm.Annotations[i];
                        _dragging = true;
                        _lastPoint = p;
                        Vm.PushCheckpoint();
                        CaptureMouse();
                        return;
                    }
                }
                Vm.SelectedAnnotation = null;
                return;

            case Tool.Crop:
            case Tool.Ocr:
                _marquee = new Rect(p, p);
                _lastPoint = p;
                CaptureMouse();
                return;

            case Tool.Text:
                {
                    var a = new TextAnnotation { Position = p, Color = Vm.CurrentColor, Text = "", FontSize = 28 };
                    _pendingText = a;
                    BeginTextEdit(a);
                    return;
                }
            case Tool.Tooltip:
                {
                    var a = new TooltipAnnotation { Position = p, Color = AccentPalette.Color(Vm.Accent), Text = "", FontSize = 22 };
                    _pendingText = a;
                    BeginTextEdit(a);
                    return;
                }
            case Tool.NumberedStep:
                {
                    var a = new NumberedStepAnnotation
                    {
                        Center = p,
                        Number = Vm.NextStepNumber(),
                        Color = AccentPalette.Color(Vm.Accent)
                    };
                    Vm.Add(a);
                    // Switch tool first — its setter clears SelectedAnnotation,
                    // so we assign selection afterwards to preserve it.
                    Vm.CurrentTool = Tool.Select;
                    Vm.SelectedAnnotation = a;
                    return;
                }
        }

        // Drawing tools that follow a drag.
        _drafting = Vm.CurrentTool switch
        {
            Tool.Shape => new ShapeAnnotation { Rect = new Rect(p, p), Color = Vm.CurrentColor, StrokeWidth = Vm.StrokeWidth },
            Tool.Arrow => new ArrowAnnotation { Start = p, End = p, Color = Vm.CurrentColor, StrokeWidth = Vm.StrokeWidth },
            Tool.DoubleArrow => new DoubleArrowAnnotation { Start = p, End = p, Color = Vm.CurrentColor, StrokeWidth = Vm.StrokeWidth },
            Tool.Line => new LineAnnotation { Start = p, End = p, Color = Vm.CurrentColor, StrokeWidth = Vm.StrokeWidth },
            Tool.Pen => new PenAnnotation { Points = new List<Point> { p }, Color = Vm.CurrentColor, StrokeWidth = Vm.StrokeWidth },
            Tool.Highlighter => new HighlighterAnnotation { Rect = new Rect(p, p), Color = Theme.Palette.HighlighterYellow },
            Tool.Blur => new BlurAnnotation { Rect = new Rect(p, p) },
            _ => null
        };
        if (_drafting != null)
        {
            _lastPoint = p;
            CaptureMouse();
            InvalidateVisual();
        }
    }

    private void OnMove(object s, MouseEventArgs e)
    {
        var p = e.GetPosition(this);

        if (_dragging && Vm.SelectedAnnotation is { } sel)
        {
            if (_resizeHandle >= 0) sel.SetHandle(_resizeHandle, p);
            else sel.Translate(p - _lastPoint);
            _lastPoint = p;
            InvalidateVisual();
            return;
        }

        if (_marquee is { } m0)
        {
            _marquee = new Rect(_lastPoint, p);
            InvalidateVisual();
            return;
        }

        if (_drafting is TwoPointAnnotation tp) tp.End = p;
        else if (_drafting is RectAnnotation ra) ra.Rect = new Rect(_lastPoint, p);
        else if (_drafting is PenAnnotation pa) pa.Points.Add(p);
        if (_drafting != null) InvalidateVisual();
    }

    private async void OnUp(object s, MouseButtonEventArgs e)
    {
        ReleaseMouseCapture();

        if (_marquee is { } m && m.Width > 3 && m.Height > 3)
        {
            var region = m;
            _marquee = null;
            if (Vm.CurrentTool == Tool.Crop)
            {
                Vm.ApplyCrop(region);
                Status?.Invoke("Cropped");
            }
            else if (Vm.CurrentTool == Tool.Ocr)
            {
                await DoOcrAsync(region);
            }
            InvalidateVisual();
            _dragging = false;
            _resizeHandle = -1;
            return;
        }
        _marquee = null;

        if (_drafting != null)
        {
            // Discard degenerate shapes.
            var b = _drafting.Bounds;
            bool tinyPoint = _drafting is TwoPointAnnotation tp && (tp.End - tp.Start).Length < 3;
            bool tinyRect = _drafting is RectAnnotation ra && (ra.Rect.Width < 3 || ra.Rect.Height < 3);
            bool tinyPen = _drafting is PenAnnotation pa && pa.Points.Count < 3;
            if (!tinyPoint && !tinyRect && !tinyPen)
            {
                var newAnnotation = _drafting;
                Vm.Add(newAnnotation);
                // Auto-switch to Select so the user can immediately move / resize
                // the shape they just drew. Order matters: the CurrentTool setter
                // clears SelectedAnnotation, so tool comes first, selection second.
                Vm.CurrentTool = Tool.Select;
                Vm.SelectedAnnotation = newAnnotation;
            }
            _drafting = null;
            InvalidateVisual();
        }

        _dragging = false;
        _resizeHandle = -1;
    }

    private async Task DoOcrAsync(Rect regionImageSpace)
    {
        try
        {
            var clamped = Rect.Intersect(regionImageSpace, new Rect(0, 0, Vm.Image.PixelWidth, Vm.Image.PixelHeight));
            if (clamped.Width < 4 || clamped.Height < 4) return;
            var crop = new CroppedBitmap(Vm.Image, new Int32Rect(
                (int)clamped.X, (int)clamped.Y, (int)clamped.Width, (int)clamped.Height));
            crop.Freeze();
            Status?.Invoke("Extracting text…");
            var text = await OcrService.RecognizeAsync(crop);
            if (string.IsNullOrWhiteSpace(text))
            {
                Status?.Invoke("No text found");
                return;
            }
            Clipboard.SetText(text);
            Status?.Invoke($"Text copied · {text.Length} chars");
        }
        catch (Exception ex)
        {
            Status?.Invoke("OCR failed: " + ex.Message);
        }
    }

    // ---- Inline text editing ----
    private void BeginTextEdit(Annotation a)
    {
        CommitTextEdit();
        Point pos;
        double fontSize;
        if (a is TextAnnotation t) { pos = t.Position; fontSize = t.FontSize; t.IsEditing = true; }
        else if (a is TooltipAnnotation tp) { pos = new Point(tp.Position.X + 12, tp.Position.Y + 8); fontSize = tp.FontSize; tp.IsEditing = true; }
        else return;

        _editor = new TextBox
        {
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Foreground = new SolidColorBrush(a is TooltipAnnotation ? Colors.White : a.Color),
            Padding = new Thickness(0),
            FontFamily = new FontFamily("Segoe UI"),
            FontWeight = FontWeights.SemiBold,
            FontSize = fontSize,
            MinWidth = 40,
            AcceptsReturn = true,
            AcceptsTab = false,
            TextWrapping = TextWrapping.NoWrap,
            Tag = a,
            Text = a is TextAnnotation t2 ? t2.Text : ((TooltipAnnotation)a).Text
        };
        SetLeft(_editor, pos.X);
        SetTop(_editor, pos.Y);
        _editor.LostKeyboardFocus += (_, _) => CommitTextEdit();
        _editor.PreviewKeyDown += (_, e) =>
        {
            // Escape or plain Enter commits. Shift+Enter falls through to the
            // TextBox and inserts a newline (AcceptsReturn = true).
            if (e.Key == Key.Escape)
            {
                e.Handled = true; CommitTextEdit(); Focus();
            }
            else if (e.Key == Key.Enter && !Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                e.Handled = true; CommitTextEdit(); Focus();
            }
        };
        _editor.TextChanged += (_, _) =>
        {
            // Propagate typing to the annotation in real time so tooltip
            // bubbles and text bounds grow with the user's input.
            if (_editor?.Tag is TextAnnotation ta) ta.Text = _editor.Text;
            else if (_editor?.Tag is TooltipAnnotation tta) tta.Text = _editor.Text;
            InvalidateVisual();
        };
        Children.Add(_editor);
        // Adding a Canvas child doesn't automatically re-run our OnRender —
        // force a repaint so the pending annotation's background shows up
        // immediately (before the user has typed anything).
        InvalidateVisual();
        // Defer focus until after the newly-added TextBox has been laid out,
        // otherwise Focus() silently no-ops and keys go to the canvas (where
        // single-letter tool shortcuts swallow them).
        var editor = _editor;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            Keyboard.Focus(editor);
        }), System.Windows.Threading.DispatcherPriority.Input);
    }

    private void CommitTextEdit()
    {
        if (_editor is null) return;
        var text = _editor.Text ?? "";
        if (_editor.Tag is TextAnnotation t) { t.Text = text; t.IsEditing = false; }
        else if (_editor.Tag is TooltipAnnotation tp) { tp.Text = text; tp.IsEditing = false; }
        Children.Remove(_editor);
        _editor = null;

        // Promote the pending annotation into the model if the user typed
        // something; otherwise discard it (no clutter from stray clicks).
        if (_pendingText is { } pending)
        {
            _pendingText = null;
            if (!string.IsNullOrWhiteSpace(text))
            {
                Vm.Add(pending);
                Vm.CurrentTool = Tool.Select;
                Vm.SelectedAnnotation = pending;
            }
        }
        InvalidateVisual();
    }
}
