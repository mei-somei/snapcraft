using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SnapCraft.Models;
using SnapCraft.Theme;

namespace SnapCraft.Capture;

/// <summary>Draws the dim veil with a clear selection cutout, border and size badge.</summary>
internal sealed class SelectionOverlayElement : FrameworkElement
{
    private Rect? _selection;
    private Color _accent = AccentPalette.Color(SnapCraft.Models.Accent.SignalRed);
    private string _label = "";

    public void Update(Rect? selectionInElementSpace, string label)
    {
        _selection = selectionInElementSpace;
        _label = label;
        InvalidateVisual();
    }

    public void SetAccent(Color c) { _accent = c; InvalidateVisual(); }

    protected override void OnRender(DrawingContext dc)
    {
        var full = new Rect(0, 0, ActualWidth, ActualHeight);
        var veil = new SolidColorBrush(Color.FromArgb(0x47, 0, 0, 0)); // ~28% dim

        if (_selection is not { } sel || sel.Width < 1 || sel.Height < 1)
        {
            dc.DrawRectangle(veil, null, full);
            return;
        }

        // Dim everything except the selection using an even-odd geometry.
        var group = new GeometryGroup { FillRule = FillRule.EvenOdd };
        group.Children.Add(new RectangleGeometry(full));
        group.Children.Add(new RectangleGeometry(sel));
        dc.DrawGeometry(veil, null, group);

        // Selection border.
        dc.DrawRectangle(null, new Pen(new SolidColorBrush(_accent), 1.5), sel);

        // Size badge above the selection.
        if (!string.IsNullOrEmpty(_label))
        {
            var ft = new FormattedText(_label, CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                12, Brushes.White, 1.0);

            double bw = ft.Width + 14, bh = ft.Height + 8;
            double bx = sel.Left;
            double by = sel.Top - bh - 6;
            if (by < 2) by = sel.Top + 6;
            var badge = new Rect(bx, by, bw, bh);
            dc.DrawRoundedRectangle(new SolidColorBrush(_accent), null, badge, 5, 5);
            dc.DrawText(ft, new Point(bx + 7, by + 4));
        }
    }
}
