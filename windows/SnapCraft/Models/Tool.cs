namespace SnapCraft.Models;

/// <summary>The 13 editor tools, mirroring the macOS SnapCraft toolbox.</summary>
public enum Tool
{
    Select,
    Crop,
    Shape,       // rectangle outline
    Arrow,       // single arrowhead
    DoubleArrow, // arrowheads both ends
    Line,
    Tooltip,     // text in a callout bubble
    Pen,         // freehand
    Highlighter, // translucent yellow, multiply
    Text,
    NumberedStep,
    Blur,        // pixelate / redact
    Ocr          // drag region -> extract text
}

public static class ToolInfo
{
    public static string Title(Tool t) => t switch
    {
        Tool.Select => "Select",
        Tool.Crop => "Crop",
        Tool.Shape => "Rectangle",
        Tool.Arrow => "Arrow",
        Tool.DoubleArrow => "Double Arrow",
        Tool.Line => "Line",
        Tool.Tooltip => "Tooltip",
        Tool.Pen => "Pen",
        Tool.Highlighter => "Highlighter",
        Tool.Text => "Text",
        Tool.NumberedStep => "Numbered Step",
        Tool.Blur => "Blur / Redact",
        Tool.Ocr => "OCR",
        _ => t.ToString()
    };

    /// <summary>Single-key shortcut shown in the tool strip.</summary>
    public static string Shortcut(Tool t) => t switch
    {
        Tool.Select => "V",
        Tool.Crop => "C",
        Tool.Shape => "R",
        Tool.Arrow => "A",
        Tool.DoubleArrow => "D",
        Tool.Line => "L",
        Tool.Tooltip => "U",
        Tool.Pen => "P",
        Tool.Highlighter => "H",
        Tool.Text => "T",
        Tool.NumberedStep => "N",
        Tool.Blur => "B",
        Tool.Ocr => "O",
        _ => ""
    };

    /// <summary>Segoe Fluent Icons / MDL2 codepoint for the tool button glyph.</summary>
    public static string Glyph(Tool t) => t switch
    {
        Tool.Select       => "", // TouchPointer
        Tool.Crop         => "", // Crop
        Tool.Shape        => "", // Multiselect (rectangle-ish)
        Tool.Arrow        => "", // Forward (right arrow)
        Tool.DoubleArrow  => "", // Switch (bidirectional)
        Tool.Line         => "", // Diagonal line
        Tool.Tooltip      => "", // Message
        Tool.Pen          => "", // Edit (pencil)
        Tool.Highlighter  => "", // Highlight
        Tool.Text         => "", // Font
        Tool.NumberedStep => "", // NumberedList
        Tool.Blur         => "", // View (eye)
        Tool.Ocr          => "", // Search
        _ => ""
    };

    /// <summary>Font used to render the glyph codepoint; falls back to MDL2 on Win 10.</summary>
    public static FontFamily GlyphFont =>
        new("Segoe Fluent Icons, Segoe MDL2 Assets");
}
