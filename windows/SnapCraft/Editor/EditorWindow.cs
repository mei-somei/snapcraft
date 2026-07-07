using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using SnapCraft.Export;
using SnapCraft.Models;
using SnapCraft.Theme;

namespace SnapCraft.Editor;

/// <summary>Main editor window: canvas + tool strip + contextual bar + status.</summary>
public sealed class EditorWindow : Window
{
    public EditorViewModel Vm { get; }
    private readonly AppSettings _settings;
    private readonly AnnotationCanvas _canvas;
    private readonly TextBlock _status;
    private readonly DispatcherTimer _statusTimer;
    private readonly Dictionary<Tool, ToggleButton> _toolButtons = new();

    /// <summary>Fired when this editor is closed with a composited pin request.</summary>
    public event Action<CapturedImage, BitmapSource>? PinRequested;

    public EditorWindow(CapturedImage captured, AppSettings settings)
    {
        _settings = settings;
        Vm = new EditorViewModel(captured, settings);
        Vm.StatusMessage += ShowStatus;
        // Reflect ViewModel-driven tool switches (e.g. auto-Select after drawing)
        // in the left tool-strip button highlights.
        Vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(EditorViewModel.CurrentTool))
                RefreshToolButtons();
        };

        Title = "SnapCraft — Editor";
        Background = new SolidColorBrush(Palette.CanvasBackdrop);
        MinWidth = 640;
        MinHeight = 480;

        // Open at 80% of the work area of the screen the user is currently on,
        // centered on that same screen.
        var cursorScreen = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position);
        var wa = cursorScreen.WorkingArea; // physical pixels on PerMonitorV2
        double scale = SystemDpiScale();
        Width = wa.Width * 0.8 / scale;
        Height = wa.Height * 0.8 / scale;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = wa.Left / scale + (wa.Width / scale - Width) / 2;
        Top = wa.Top / scale + (wa.Height / scale - Height) / 2;

        _canvas = new AnnotationCanvas(Vm);
        _canvas.Status += ShowStatus;

        var scroller = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Padding = new Thickness(16),
            Content = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { _canvas }
            }
        };
        // Shift + wheel -> horizontal scroll (Windows convention).
        scroller.PreviewMouseWheel += (_, e) =>
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - e.Delta);
                e.Handled = true;
            }
        };

        var toolStrip = BuildToolStrip();
        var contextBar = BuildContextualBar();

        _status = new TextBlock
        {
            Foreground = Brushes.White,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Padding = new Thickness(10, 6, 10, 6),
            Text = ""
        };
        var statusHost = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x1A, 0x18, 0x14)),
            CornerRadius = new CornerRadius(6),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 16, 16),
            Visibility = Visibility.Hidden,
            Child = _status
        };
        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.4) };
        _statusTimer.Tick += (_, _) => { _statusTimer.Stop(); statusHost.Visibility = Visibility.Hidden; };

        var centerHost = new Grid();
        centerHost.Children.Add(scroller);
        centerHost.Children.Add(statusHost);

        var root = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(contextBar, Dock.Top);
        DockPanel.SetDock(toolStrip, Dock.Left);
        root.Children.Add(contextBar);
        root.Children.Add(toolStrip);
        root.Children.Add(centerHost);
        Content = root;

        HookShortcuts();
        Focus();
    }

    private void ShowStatus(string msg)
    {
        _status.Text = msg;
        ((Border)((Grid)((DockPanel)Content).Children[2]).Children[1]).Visibility = Visibility.Visible;
        _statusTimer.Stop();
        _statusTimer.Start();
    }

    // ---- Tool strip (left) ----
    private FrameworkElement BuildToolStrip()
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Vertical,
            Width = 60,
            Background = new SolidColorBrush(Palette.Surface)
        };
        panel.Children.Add(Spacer(8));

        foreach (Tool t in Enum.GetValues<Tool>())
        {
            var btn = new ToggleButton
            {
                Content = new StackPanel
                {
                    Children =
                    {
                        new TextBlock
                        {
                            Text = ToolInfo.Glyph(t),
                            FontFamily = ToolInfo.GlyphFont,
                            FontSize = 18,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Foreground = new SolidColorBrush(Palette.Text)
                        },
                        new TextBlock
                        {
                            Text = ToolInfo.Shortcut(t),
                            FontSize = 9,
                            Margin = new Thickness(0, 2, 0, 0),
                            HorizontalAlignment = HorizontalAlignment.Center,
                            Foreground = new SolidColorBrush(Palette.TextFaint)
                        }
                    }
                },
                Margin = new Thickness(6, 2, 6, 2),
                Padding = new Thickness(0, 6, 0, 6),
                Background = Brushes.Transparent,
                BorderBrush = Brushes.Transparent,
                ToolTip = $"{ToolInfo.Title(t)} ({ToolInfo.Shortcut(t)})"
            };
            var localTool = t;
            btn.Click += (_, _) => { Vm.CurrentTool = localTool; RefreshToolButtons(); };
            _toolButtons[t] = btn;
            panel.Children.Add(btn);
        }

        panel.Children.Add(Spacer(12));

        var undoBtn = new Button
        {
            Content = "Undo",
            Margin = new Thickness(6, 2, 6, 2),
            Padding = new Thickness(4, 6, 4, 6),
            Background = Brushes.Transparent,
            BorderBrush = new SolidColorBrush(Palette.Border)
        };
        undoBtn.Click += (_, _) => Vm.Undo();
        var redoBtn = new Button
        {
            Content = "Redo",
            Margin = new Thickness(6, 2, 6, 2),
            Padding = new Thickness(4, 6, 4, 6),
            Background = Brushes.Transparent,
            BorderBrush = new SolidColorBrush(Palette.Border)
        };
        redoBtn.Click += (_, _) => Vm.Redo();
        panel.Children.Add(undoBtn);
        panel.Children.Add(redoBtn);

        RefreshToolButtons();
        return new Border
        {
            Child = panel,
            BorderBrush = new SolidColorBrush(Palette.Border),
            BorderThickness = new Thickness(0, 0, 1, 0)
        };
    }

    private void RefreshToolButtons()
    {
        foreach (var (t, b) in _toolButtons)
        {
            b.IsChecked = (t == Vm.CurrentTool);
            b.Background = b.IsChecked == true
                ? new SolidColorBrush(Palette.Fill)
                : Brushes.Transparent;
        }
    }

    // ---- Contextual bar (top) ----
    private FrameworkElement BuildContextualBar()
    {
        var host = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Background = new SolidColorBrush(Palette.Surface)
        };
        host.Children.Add(Spacer(12, horizontal: true));

        // Fixed color swatches + accent. Clicking a swatch updates the default
        // for future annotations AND recolors the currently-selected one.
        foreach (var color in Palette.Swatches)
        {
            var c = color;
            host.Children.Add(SwatchButton(c, () => { Vm.CurrentColor = c; Vm.ApplyColorToSelection(c); }));
        }
        var accentColor = AccentPalette.Color(Vm.Accent);
        host.Children.Add(SwatchButton(accentColor, () => { Vm.CurrentColor = accentColor; Vm.ApplyColorToSelection(accentColor); }, ring: true));

        host.Children.Add(new Border
        {
            Width = 1,
            Height = 22,
            Background = new SolidColorBrush(Palette.Border),
            Margin = new Thickness(10, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center
        });

        // Stroke width dots.
        host.Children.Add(StrokeDot(Palette.StrokeThin, 6));
        host.Children.Add(StrokeDot(Palette.StrokeMedium, 9));
        host.Children.Add(StrokeDot(Palette.StrokeThick, 13));

        // Spacer -> right side actions.
        host.Children.Add(new FrameworkElement { Width = 24 });

        host.Children.Add(ActionButton("Copy", "Copy to clipboard (Ctrl+C)", CopyToClipboard));
        host.Children.Add(ActionButton("Save", "Save (Ctrl+S)", SaveAuto));
        host.Children.Add(ActionButton("Save As…", "Save As (Ctrl+Shift+S)", SaveAs));
        host.Children.Add(ActionButton("Pin", "Pin to screen (Ctrl+Alt+P)", PinCurrent));

        host.Children.Add(new Border
        {
            Width = 1,
            Height = 22,
            Background = new SolidColorBrush(Palette.Border),
            Margin = new Thickness(10, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center
        });
        host.Children.Add(ActionButton("−", "Zoom out (Ctrl+-)", () => Vm.Zoom -= 0.1));
        host.Children.Add(ActionButton("＋", "Zoom in (Ctrl+=)", () => Vm.Zoom += 0.1));
        host.Children.Add(ActionButton("Grid", "Toggle grid (G)", () => Vm.ShowGrid = !Vm.ShowGrid));

        return new Border
        {
            Child = host,
            BorderBrush = new SolidColorBrush(Palette.Border),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(4)
        };
    }

    private FrameworkElement SwatchButton(Color color, Action onClick, bool ring = false)
    {
        var btn = new Button
        {
            Width = 22,
            Height = 22,
            Margin = new Thickness(3, 4, 3, 4),
            Padding = new Thickness(0),
            Background = new SolidColorBrush(color),
            BorderThickness = ring ? new Thickness(2) : new Thickness(1),
            BorderBrush = new SolidColorBrush(ring ? Palette.BorderStrong : Palette.Border),
            Cursor = Cursors.Hand,
            Focusable = false
        };
        btn.Template = RoundButtonTemplate();
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static ControlTemplate RoundButtonTemplate()
    {
        var t = new ControlTemplate(typeof(Button));
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
        border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
        border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
        t.VisualTree = border;
        return t;
    }

    private FrameworkElement StrokeDot(double width, double displayDiameter)
    {
        var btn = new Button
        {
            Width = 24,
            Height = 24,
            Margin = new Thickness(2, 4, 2, 4),
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Focusable = false,
            Content = new Ellipse
            {
                Width = displayDiameter,
                Height = displayDiameter,
                Fill = new SolidColorBrush(Palette.Text)
            }
        };
        btn.Click += (_, _) =>
        {
            Vm.StrokeWidth = width;
            Vm.ApplyStrokeToSelection(width);
            ShowStatus($"Stroke {width}");
        };
        return btn;
    }

    private FrameworkElement ActionButton(string label, string tooltip, Action onClick)
    {
        var btn = new Button
        {
            Content = label,
            ToolTip = tooltip,
            Margin = new Thickness(3, 4, 3, 4),
            Padding = new Thickness(10, 4, 10, 4),
            Background = Brushes.Transparent,
            BorderBrush = new SolidColorBrush(Palette.Border),
            Cursor = Cursors.Hand,
            Focusable = false
        };
        btn.Click += (_, _) => onClick();
        return btn;
    }

    private static FrameworkElement Spacer(double px, bool horizontal = false) =>
        new FrameworkElement { Width = horizontal ? px : 1, Height = horizontal ? 1 : px };

    // ---- Compositing + actions ----
    public BitmapSource Composite()
    {
        int w = Vm.Image.PixelWidth, h = Vm.Image.PixelHeight;
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawImage(Vm.Image, new Rect(0, 0, w, h));
            var ctx = new RenderContext { Dc = dc, SourceImage = Vm.Image, PixelsPerDip = 1.0, ForExport = true };
            foreach (var a in Vm.Annotations) a.Render(ctx);
        }
        rtb.Render(visual);
        rtb.Freeze();
        return rtb;
    }

    private void CopyToClipboard()
    {
        var img = Composite();
        var r = Exporter.CopyToClipboard(img);
        ShowStatus(r.Result == ExportResult.Copied ? "Copied to clipboard" : $"Copy failed: {r.Error}");
    }
    private void SaveAuto()
    {
        var img = Composite();
        var r = Exporter.SaveAuto(img, _settings);
        ShowStatus(r.Result == ExportResult.Saved
            ? $"Saved · {System.IO.Path.GetFileName(r.Path!)}"
            : $"Save failed: {r.Error}");
    }
    private void SaveAs()
    {
        var img = Composite();
        var r = Exporter.SaveAs(img, _settings);
        if (r.Result == ExportResult.Saved) ShowStatus($"Saved · {System.IO.Path.GetFileName(r.Path!)}");
        else if (r.Result == ExportResult.Failed) ShowStatus($"Save failed: {r.Error}");
    }
    private void PinCurrent()
    {
        var img = Composite();
        var captured = new CapturedImage { Image = img, ScreenBounds = Vm.ScreenBounds, InPlace = false };
        PinRequested?.Invoke(captured, img);
        var pin = new PinWindow(captured, img);
        pin.Show();
    }

    // ---- Shortcuts ----
    private void HookShortcuts()
    {
        PreviewKeyDown += (_, e) =>
        {
            // Any focused editable text control owns its own keystrokes —
            // don't let letter-key tool shortcuts steal them.
            if (Keyboard.FocusedElement is TextBox) return;
            bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            bool shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            bool alt = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);

            if (ctrl && e.Key == Key.Z) { Vm.Undo(); e.Handled = true; return; }
            if (ctrl && (e.Key == Key.Y || (shift && e.Key == Key.Z))) { Vm.Redo(); e.Handled = true; return; }
            if (ctrl && e.Key == Key.C) { CopyToClipboard(); e.Handled = true; return; }
            if (ctrl && shift && e.Key == Key.S) { SaveAs(); e.Handled = true; return; }
            if (ctrl && e.Key == Key.S) { SaveAuto(); e.Handled = true; return; }
            if (ctrl && alt && e.Key == Key.P) { PinCurrent(); e.Handled = true; return; }
            if (ctrl && (e.Key == Key.OemPlus || e.Key == Key.Add)) { Vm.Zoom += 0.1; e.Handled = true; return; }
            if (ctrl && (e.Key == Key.OemMinus || e.Key == Key.Subtract)) { Vm.Zoom -= 0.1; e.Handled = true; return; }
            if (e.Key == Key.Delete || e.Key == Key.Back) { Vm.DeleteSelected(); e.Handled = true; return; }
            if (e.Key == Key.G) { Vm.ShowGrid = !Vm.ShowGrid; e.Handled = true; return; }

            if (Keyboard.Modifiers == ModifierKeys.None)
            {
                Tool? t = e.Key switch
                {
                    Key.V => Tool.Select,
                    Key.C => Tool.Crop,
                    Key.R => Tool.Shape,
                    Key.A => Tool.Arrow,
                    Key.D => Tool.DoubleArrow,
                    Key.L => Tool.Line,
                    Key.U => Tool.Tooltip,
                    Key.P => Tool.Pen,
                    Key.H => Tool.Highlighter,
                    Key.T => Tool.Text,
                    Key.N => Tool.NumberedStep,
                    Key.B => Tool.Blur,
                    Key.O => Tool.Ocr,
                    _ => null
                };
                if (t is { } tool) { Vm.CurrentTool = tool; RefreshToolButtons(); e.Handled = true; }
            }
        };
    }

    private static double SystemDpiScale()
    {
        using var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
        return g.DpiX / 96.0;
    }
}
