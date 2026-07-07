using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SnapCraft.Models;

/// <summary>Context passed to annotations when they draw themselves.</summary>
public sealed class RenderContext
{
    public required DrawingContext Dc { get; init; }
    /// <summary>Original capture pixels, in image space. Used by blur/pixelate.</summary>
    public BitmapSource? SourceImage { get; init; }
    /// <summary>Device-independent pixel ratio for text rendering.</summary>
    public double PixelsPerDip { get; init; } = 1.0;
    public bool ForExport { get; init; }
}

/// <summary>
/// Base for every drawable annotation. All geometry is stored in IMAGE-space
/// coordinates so annotations survive zoom and export at native resolution.
/// </summary>
public abstract class Annotation
{
    public Color Color { get; set; } = Colors.Red;
    public double StrokeWidth { get; set; } = Theme.Palette.StrokeMedium;

    public abstract void Render(RenderContext ctx);
    public abstract bool HitTest(Point p, double tolerance);
    public abstract Rect Bounds { get; }
    public abstract void Translate(Vector delta);

    /// <summary>Resize handles in image space (empty = move-only).</summary>
    public virtual IReadOnlyList<Point> Handles => Array.Empty<Point>();
    public virtual void SetHandle(int index, Point p) { }

    public abstract Annotation Clone();

    protected static readonly Typeface UiTypeface =
        new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    protected FormattedText MakeText(string text, double fontSize, Color color, double ppd) =>
        new(string.IsNullOrEmpty(text) ? " " : text,
            CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            UiTypeface, fontSize, new SolidColorBrush(color), ppd);

    protected Pen StrokePen() => new(new SolidColorBrush(Color), StrokeWidth)
    {
        StartLineCap = PenLineCap.Round,
        EndLineCap = PenLineCap.Round,
        LineJoin = PenLineJoin.Round
    };

    protected static double DistanceToSegment(Point p, Point a, Point b)
    {
        var ab = b - a;
        double len2 = ab.LengthSquared;
        if (len2 < 1e-6) return (p - a).Length;
        double t = Math.Clamp(((p - a) * ab) / len2, 0, 1);
        var proj = a + ab * t;
        return (p - proj).Length;
    }
}

// ---------------------------------------------------------------------------
// Two-point annotations: Line, Arrow, DoubleArrow
// ---------------------------------------------------------------------------

public abstract class TwoPointAnnotation : Annotation
{
    public Point Start { get; set; }
    public Point End { get; set; }

    public override Rect Bounds => new Rect(Start, End);

    public override bool HitTest(Point p, double tolerance) =>
        DistanceToSegment(p, Start, End) <= tolerance + StrokeWidth / 2;

    public override void Translate(Vector d) { Start += d; End += d; }

    public override IReadOnlyList<Point> Handles => new[] { Start, End };
    public override void SetHandle(int index, Point p)
    {
        if (index == 0) Start = p; else End = p;
    }

    /// <summary>
    /// Draws a filled, notched arrowhead (macOS Preview / SnapCraft style)
    /// with the tip at <paramref name="tip"/> pointing away from <paramref name="from"/>.
    /// Returns the notch point on the shaft axis, so the caller can end the
    /// shaft there instead of running it all the way to the tip.
    /// </summary>
    protected Point DrawArrowHead(DrawingContext dc, Point tip, Point from)
    {
        var dir = tip - from;
        if (dir.Length < 0.001) return tip;
        dir.Normalize();

        double headLength = Math.Max(14, StrokeWidth * 3.6);
        double headHalfWidth = headLength * 0.42;
        double notchDepth = headLength * 0.28;

        var normal = new Vector(-dir.Y, dir.X);
        var wingBase = tip - dir * headLength;
        var notch = tip - dir * (headLength - notchDepth);
        var wingR = wingBase + normal * headHalfWidth;
        var wingL = wingBase - normal * headHalfWidth;

        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            g.BeginFigure(tip, true, true);
            g.LineTo(wingR, true, false);
            g.LineTo(notch, true, false);
            g.LineTo(wingL, true, false);
        }
        geo.Freeze();
        dc.DrawGeometry(new SolidColorBrush(Color), null, geo);
        return notch;
    }
}

public sealed class LineAnnotation : TwoPointAnnotation
{
    public override void Render(RenderContext ctx) => ctx.Dc.DrawLine(StrokePen(), Start, End);
    public override Annotation Clone() => new LineAnnotation { Start = Start, End = End, Color = Color, StrokeWidth = StrokeWidth };
}

public sealed class ArrowAnnotation : TwoPointAnnotation
{
    public override void Render(RenderContext ctx)
    {
        // Draw the head first so we know the notch point, then run the shaft
        // from Start to the notch. This keeps the round line-cap hidden inside
        // the arrowhead instead of protruding past the tip.
        var notch = DrawArrowHead(ctx.Dc, End, Start);
        if ((notch - Start).Length > 0.5)
            ctx.Dc.DrawLine(StrokePen(), Start, notch);
    }
    public override Annotation Clone() => new ArrowAnnotation { Start = Start, End = End, Color = Color, StrokeWidth = StrokeWidth };
}

public sealed class DoubleArrowAnnotation : TwoPointAnnotation
{
    public override void Render(RenderContext ctx)
    {
        var notchEnd = DrawArrowHead(ctx.Dc, End, Start);
        var notchStart = DrawArrowHead(ctx.Dc, Start, End);
        if ((notchEnd - notchStart).Length > 0.5)
            ctx.Dc.DrawLine(StrokePen(), notchStart, notchEnd);
    }
    public override Annotation Clone() => new DoubleArrowAnnotation { Start = Start, End = End, Color = Color, StrokeWidth = StrokeWidth };
}

// ---------------------------------------------------------------------------
// Rect-based annotations: Shape, Highlighter, Blur
// ---------------------------------------------------------------------------

public abstract class RectAnnotation : Annotation
{
    public Rect Rect { get; set; }

    public override Rect Bounds => Rect;
    public override void Translate(Vector d) => Rect = Rect.WithOffset(d);

    public override IReadOnlyList<Point> Handles => new[]
    {
        Rect.TopLeft, Rect.TopRight, Rect.BottomRight, Rect.BottomLeft
    };

    public override void SetHandle(int index, Point p)
    {
        double l = Rect.Left, t = Rect.Top, r = Rect.Right, b = Rect.Bottom;
        switch (index)
        {
            case 0: l = p.X; t = p.Y; break;
            case 1: r = p.X; t = p.Y; break;
            case 2: r = p.X; b = p.Y; break;
            case 3: l = p.X; b = p.Y; break;
        }
        Rect = new Rect(new Point(Math.Min(l, r), Math.Min(t, b)),
                        new Point(Math.Max(l, r), Math.Max(t, b)));
    }
}

public sealed class ShapeAnnotation : RectAnnotation
{
    public override void Render(RenderContext ctx) =>
        ctx.Dc.DrawRoundedRectangle(null, StrokePen(), Rect, 2, 2);

    public override bool HitTest(Point p, double tolerance)
    {
        var inflated = Rect; inflated.Inflate(tolerance + StrokeWidth, tolerance + StrokeWidth);
        var inner = Rect; inner.Inflate(-(tolerance + StrokeWidth), -(tolerance + StrokeWidth));
        return inflated.Contains(p) && !(inner.Width > 0 && inner.Height > 0 && inner.Contains(p));
    }

    public override Annotation Clone() => new ShapeAnnotation { Rect = Rect, Color = Color, StrokeWidth = StrokeWidth };
}

public sealed class HighlighterAnnotation : RectAnnotation
{
    public override void Render(RenderContext ctx)
    {
        // Translucent multiply-style fill.
        var brush = new SolidColorBrush(Color) { Opacity = 0.35 };
        ctx.Dc.DrawRectangle(brush, null, Rect);
    }

    public override bool HitTest(Point p, double tolerance)
    {
        var r = Rect; r.Inflate(tolerance, tolerance);
        return r.Contains(p);
    }

    public override Annotation Clone() => new HighlighterAnnotation { Rect = Rect, Color = Color, StrokeWidth = StrokeWidth };
}

public sealed class BlurAnnotation : RectAnnotation
{
    public int PixelSize { get; set; } = 12;

    // Cache the expensive pixelated bitmap; invalidate when Rect / PixelSize / source changes.
    private BitmapSource? _cachedPixelated;
    private Rect _cachedRect;
    private int _cachedPixelSize;
    private BitmapSource? _cachedSource;

    public override void Render(RenderContext ctx)
    {
        if (Rect.Width < 1 || Rect.Height < 1) return;
        if (ctx.SourceImage is { } src)
        {
            if (_cachedPixelated == null
                || _cachedRect != Rect
                || _cachedPixelSize != PixelSize
                || !ReferenceEquals(_cachedSource, src))
            {
                _cachedPixelated = Pixelate(src, Rect, PixelSize);
                _cachedRect = Rect;
                _cachedPixelSize = PixelSize;
                _cachedSource = src;
            }
            if (_cachedPixelated != null)
            {
                ctx.Dc.DrawImage(_cachedPixelated, Rect);
                return;
            }
        }
        // Fallback: solid neutral block.
        ctx.Dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(120, 120, 120)), null, Rect);
    }

    public override bool HitTest(Point p, double tolerance)
    {
        var r = Rect; r.Inflate(tolerance, tolerance);
        return r.Contains(p);
    }

    public override Annotation Clone() =>
        new BlurAnnotation { Rect = Rect, Color = Color, StrokeWidth = StrokeWidth, PixelSize = PixelSize };

    private static BitmapSource? Pixelate(BitmapSource src, Rect region, int block)
    {
        var clamped = Rect.Intersect(region, new Rect(0, 0, src.PixelWidth, src.PixelHeight));
        if (clamped.IsEmpty || clamped.Width < 1 || clamped.Height < 1) return null;

        var crop = new CroppedBitmap(src, new Int32Rect(
            (int)clamped.X, (int)clamped.Y,
            Math.Max(1, (int)clamped.Width), Math.Max(1, (int)clamped.Height)));

        int smallW = Math.Max(1, (int)(clamped.Width / block));
        int smallH = Math.Max(1, (int)(clamped.Height / block));

        var down = new TransformedBitmap(crop, new ScaleTransform(
            (double)smallW / crop.PixelWidth, (double)smallH / crop.PixelHeight));
        var downFrozen = new WriteableBitmap(down);

        // Nearest-neighbour upscale back to region size to get chunky pixels.
        var up = new TransformedBitmap(downFrozen, new ScaleTransform(
            clamped.Width / downFrozen.PixelWidth, clamped.Height / downFrozen.PixelHeight));
        RenderOptions.SetBitmapScalingMode(up, BitmapScalingMode.NearestNeighbor);
        return up;
    }
}

// ---------------------------------------------------------------------------
// Freehand pen
// ---------------------------------------------------------------------------

public sealed class PenAnnotation : Annotation
{
    public List<Point> Points { get; set; } = new();

    private StreamGeometry? _cachedGeo;
    private int _cachedCount;
    private Point _cachedLastPoint;
    private Pen? _cachedPen;
    private double _cachedStroke;
    private Color _cachedColor;

    public override void Render(RenderContext ctx)
    {
        if (Points.Count < 2) return;

        // Rebuild geometry only when the point list has actually grown
        // (or been replaced by a Translate mutation).
        bool needRebuild = _cachedGeo == null
            || _cachedCount != Points.Count
            || Points[^1] != _cachedLastPoint;
        if (needRebuild)
        {
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                g.BeginFigure(Points[0], false, false);
                g.PolyLineTo(Points.Skip(1).ToList(), true, true);
            }
            geo.Freeze();
            _cachedGeo = geo;
            _cachedCount = Points.Count;
            _cachedLastPoint = Points[^1];
        }

        if (_cachedPen == null || _cachedStroke != StrokeWidth || _cachedColor != Color)
        {
            _cachedPen = StrokePen();
            _cachedStroke = StrokeWidth;
            _cachedColor = Color;
        }
        ctx.Dc.DrawGeometry(null, _cachedPen, _cachedGeo!);
    }

    public override bool HitTest(Point p, double tolerance)
    {
        for (int i = 1; i < Points.Count; i++)
            if (DistanceToSegment(p, Points[i - 1], Points[i]) <= tolerance + StrokeWidth) return true;
        return false;
    }

    public override Rect Bounds
    {
        get
        {
            if (Points.Count == 0) return Rect.Empty;
            double minX = Points.Min(p => p.X), minY = Points.Min(p => p.Y);
            double maxX = Points.Max(p => p.X), maxY = Points.Max(p => p.Y);
            return new Rect(minX, minY, maxX - minX, maxY - minY);
        }
    }

    public override void Translate(Vector d)
    {
        for (int i = 0; i < Points.Count; i++) Points[i] += d;
    }

    public override Annotation Clone() =>
        new PenAnnotation { Points = new List<Point>(Points), Color = Color, StrokeWidth = StrokeWidth };
}

// ---------------------------------------------------------------------------
// Text, Tooltip, Numbered Step
// ---------------------------------------------------------------------------

public sealed class TextAnnotation : Annotation
{
    public Point Position { get; set; }
    public string Text { get; set; } = "Text";
    public double FontSize { get; set; } = 28;
    /// <summary>True while the inline TextBox is on-screen — the annotation
    /// suppresses its own text so it doesn't ghost behind the editor.</summary>
    public bool IsEditing { get; set; }

    public override void Render(RenderContext ctx)
    {
        if (IsEditing) return;
        var ft = MakeText(Text, FontSize, Color, ctx.PixelsPerDip);
        ctx.Dc.DrawText(ft, Position);
    }

    public override Rect Bounds
    {
        get
        {
            var ft = MakeText(Text, FontSize, Color, 1.0);
            return new Rect(Position, new Size(ft.WidthIncludingTrailingWhitespace, ft.Height));
        }
    }

    public override bool HitTest(Point p, double tolerance)
    {
        var b = Bounds; b.Inflate(tolerance, tolerance);
        return b.Contains(p);
    }

    public override void Translate(Vector d) => Position += d;

    public override Annotation Clone() =>
        new TextAnnotation { Position = Position, Text = Text, FontSize = FontSize, Color = Color, StrokeWidth = StrokeWidth };
}

public sealed class TooltipAnnotation : Annotation
{
    public Point Position { get; set; }
    public string Text { get; set; } = "Note";
    public double FontSize { get; set; } = 22;
    /// <summary>True while the inline TextBox is on-screen — the annotation
    /// still draws its bubble background but suppresses text to avoid ghosting.</summary>
    public bool IsEditing { get; set; }
    private const double Pad = 12;

    private Rect BubbleRect(double ppd)
    {
        var ft = MakeText(Text, FontSize, Colors.White, ppd);
        double w = ft.WidthIncludingTrailingWhitespace + Pad * 2;
        double h = ft.Height + Pad * 1.4;
        // While the editor is open with no text yet, give the bubble a visible
        // minimum footprint so the user can see where they'll be typing.
        if (IsEditing && string.IsNullOrEmpty(Text))
        {
            w = Math.Max(w, FontSize * 5);
            h = Math.Max(h, FontSize * 1.6);
        }
        return new Rect(Position, new Size(w, h));
    }

    public override void Render(RenderContext ctx)
    {
        var rect = BubbleRect(ctx.PixelsPerDip);
        var bubble = new SolidColorBrush(Color);
        ctx.Dc.DrawRoundedRectangle(bubble, null, rect, 8, 8);
        // little tail
        var geo = new StreamGeometry();
        using (var g = geo.Open())
        {
            var bx = rect.Left + rect.Width * 0.25;
            g.BeginFigure(new Point(bx, rect.Bottom), true, true);
            g.LineTo(new Point(bx + 14, rect.Bottom), true, false);
            g.LineTo(new Point(bx + 4, rect.Bottom + 14), true, false);
        }
        ctx.Dc.DrawGeometry(bubble, null, geo);

        if (IsEditing) return; // TextBox overlay draws the text itself
        var textColor = Contrast(Color);
        var ft = MakeText(Text, FontSize, textColor, ctx.PixelsPerDip);
        ctx.Dc.DrawText(ft, new Point(rect.Left + Pad, rect.Top + Pad * 0.7));
    }

    public override Rect Bounds => BubbleRect(1.0);

    public override bool HitTest(Point p, double tolerance)
    {
        var b = Bounds; b.Inflate(tolerance, tolerance);
        return b.Contains(p);
    }

    public override void Translate(Vector d) => Position += d;

    public override Annotation Clone() =>
        new TooltipAnnotation { Position = Position, Text = Text, FontSize = FontSize, Color = Color, StrokeWidth = StrokeWidth };

    private static Color Contrast(Color c)
    {
        double luma = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
        return luma > 0.6 ? Colors.Black : Colors.White;
    }
}

public sealed class NumberedStepAnnotation : Annotation
{
    public Point Center { get; set; }
    public int Number { get; set; } = 1;
    public double Radius { get; set; } = 20;

    public override void Render(RenderContext ctx)
    {
        var fill = new SolidColorBrush(Color);
        ctx.Dc.DrawEllipse(fill, new Pen(Brushes.White, 2), Center, Radius, Radius);
        var ft = MakeText(Number.ToString(), Radius * 1.1,
            NumberedStepAnnotation.Contrast(Color), ctx.PixelsPerDip);
        ctx.Dc.DrawText(ft, new Point(Center.X - ft.Width / 2, Center.Y - ft.Height / 2));
    }

    public override Rect Bounds =>
        new(Center.X - Radius, Center.Y - Radius, Radius * 2, Radius * 2);

    public override bool HitTest(Point p, double tolerance) =>
        (p - Center).Length <= Radius + tolerance;

    public override void Translate(Vector d) => Center += d;

    public override Annotation Clone() =>
        new NumberedStepAnnotation { Center = Center, Number = Number, Radius = Radius, Color = Color, StrokeWidth = StrokeWidth };

    private static Color Contrast(Color c)
    {
        double luma = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
        return luma > 0.6 ? Colors.Black : Colors.White;
    }
}

internal static class RectExtensions
{
    public static Rect WithOffset(this Rect r, Vector d) =>
        new(r.X + d.X, r.Y + d.Y, r.Width, r.Height);
}
