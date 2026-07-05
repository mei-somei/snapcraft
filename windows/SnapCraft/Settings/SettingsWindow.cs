using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SnapCraft.Models;
using SnapCraft.Theme;

namespace SnapCraft.Settings;

/// <summary>Tabbed preferences window: Appearance / Behavior / Saving / Shortcuts.</summary>
public sealed class SettingsWindow : Window
{
    private readonly AppController _app;
    private AppSettings S => _app.Settings;

    public SettingsWindow(AppController app)
    {
        _app = app;
        Title = "SnapCraft — Settings";
        Width = 560; Height = 480;
        MinWidth = 480; MinHeight = 380;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Palette.Surface);

        var tabs = new TabControl { Margin = new Thickness(12) };
        tabs.Items.Add(new TabItem { Header = "Appearance", Content = BuildAppearance() });
        tabs.Items.Add(new TabItem { Header = "Behavior", Content = BuildBehavior() });
        tabs.Items.Add(new TabItem { Header = "Saving", Content = BuildSaving() });
        tabs.Items.Add(new TabItem { Header = "Shortcuts", Content = BuildShortcuts() });
        Content = tabs;
    }

    // ---- Panels ----
    private FrameworkElement BuildAppearance()
    {
        var panel = SectionPanel();

        panel.Children.Add(Header("Theme"));
        var themeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        foreach (var mode in new[] { ThemeMode.Light, ThemeMode.Dark, ThemeMode.Auto })
        {
            var rb = new RadioButton { Content = mode.ToString(), GroupName = "theme", Margin = new Thickness(0, 0, 16, 0), IsChecked = S.Theme == mode };
            var localMode = mode;
            rb.Checked += (_, _) => S.Theme = localMode;
            themeRow.Children.Add(rb);
        }
        panel.Children.Add(themeRow);

        panel.Children.Add(Header("Annotation accent"));
        var accents = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
        foreach (var a in AccentPalette.All)
        {
            var swatch = new Ellipse
            {
                Width = 28, Height = 28,
                Margin = new Thickness(0, 0, 10, 0),
                Fill = new SolidColorBrush(AccentPalette.Color(a)),
                Stroke = new SolidColorBrush(a == S.Accent ? Palette.Text : Palette.Border),
                StrokeThickness = a == S.Accent ? 3 : 1,
                Cursor = Cursors.Hand,
                ToolTip = AccentPalette.Title(a)
            };
            var la = a;
            swatch.MouseLeftButtonDown += (_, _) => { S.Accent = la; foreach (var c in accents.Children.OfType<Ellipse>()) { c.StrokeThickness = 1; c.Stroke = new SolidColorBrush(Palette.Border); } swatch.Stroke = new SolidColorBrush(Palette.Text); swatch.StrokeThickness = 3; };
            accents.Children.Add(swatch);
        }
        panel.Children.Add(accents);

        return Scroll(panel);
    }

    private FrameworkElement BuildBehavior()
    {
        var panel = SectionPanel();
        panel.Children.Add(Toggle("Launch at login", S.LaunchAtLogin, v => S.LaunchAtLogin = v, "UI only in this build; hook to Startup registry key if desired."));
        panel.Children.Add(Toggle("Show icon in menu bar", S.ShowTrayIcon, v => { S.ShowTrayIcon = v; }, "Hides the tray icon on next launch."));
        panel.Children.Add(Toggle("Play capture sound", S.PlayCaptureSound, v => S.PlayCaptureSound = v));
        return Scroll(panel);
    }

    private FrameworkElement BuildSaving()
    {
        var panel = SectionPanel();

        panel.Children.Add(Header("Save location"));
        var folderRow = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 12) };
        var folderText = new TextBox { Text = S.SaveFolder, IsReadOnly = true, Padding = new Thickness(8, 4, 8, 4) };
        var browse = new Button { Content = "Choose…", Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(10, 4, 10, 4) };
        DockPanel.SetDock(browse, Dock.Right);
        browse.Click += (_, _) =>
        {
            var dlg = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = Directory.Exists(S.SaveFolder) ? S.SaveFolder : AppSettings.DefaultSaveFolder() };
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                S.SaveFolder = dlg.SelectedPath;
                folderText.Text = dlg.SelectedPath;
            }
        };
        folderRow.Children.Add(browse);
        folderRow.Children.Add(folderText);
        panel.Children.Add(folderRow);

        panel.Children.Add(Header("File format"));
        var fmt = new ComboBox { Width = 160, Margin = new Thickness(0, 0, 0, 12) };
        foreach (var f in new[] { FileFormat.Png, FileFormat.Jpeg, FileFormat.Tiff })
            fmt.Items.Add(new ComboBoxItem { Content = f.ToString(), Tag = f, IsSelected = f == S.FileFormat });
        fmt.SelectionChanged += (_, _) => { if (fmt.SelectedItem is ComboBoxItem it && it.Tag is FileFormat f) S.FileFormat = f; };
        panel.Children.Add(fmt);

        panel.Children.Add(Toggle("Copy to clipboard on capture", S.CopyToClipboard, v => S.CopyToClipboard = v));

        return Scroll(panel);
    }

    private FrameworkElement BuildShortcuts()
    {
        var panel = SectionPanel();
        panel.Children.Add(ShortcutRow("Fullscreen", S.FullscreenHotKey, v => S.FullscreenHotKey = v));
        panel.Children.Add(ShortcutRow("Selected Area", S.RegionHotKey, v => S.RegionHotKey = v));
        panel.Children.Add(ShortcutRow("Window", S.WindowHotKey, v => S.WindowHotKey = v));
        panel.Children.Add(ShortcutRow("Pin Last", S.PinLastHotKey, v => S.PinLastHotKey = v));
        panel.Children.Add(new TextBlock
        {
            Text = "Changes apply when you close this window.",
            FontSize = 11,
            Foreground = new SolidColorBrush(Palette.TextFaint),
            Margin = new Thickness(0, 12, 0, 0)
        });
        return Scroll(panel);
    }

    // ---- Helpers ----
    private FrameworkElement ShortcutRow(string label, KeyCombo initial, Action<KeyCombo> onChange)
    {
        var row = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 10) };
        var lbl = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Width = 160 };
        var recorder = new ShortcutRecorderButton(initial);
        recorder.ValueChanged += () => onChange(recorder.Value);
        DockPanel.SetDock(lbl, Dock.Left);
        DockPanel.SetDock(recorder, Dock.Left);
        row.Children.Add(lbl);
        row.Children.Add(recorder);
        return row;
    }

    private FrameworkElement Toggle(string text, bool initial, Action<bool> onChange, string? hint = null)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        var cb = new CheckBox { Content = text, IsChecked = initial };
        cb.Checked += (_, _) => onChange(true);
        cb.Unchecked += (_, _) => onChange(false);
        stack.Children.Add(cb);
        if (!string.IsNullOrEmpty(hint))
            stack.Children.Add(new TextBlock
            {
                Text = hint, FontSize = 11,
                Foreground = new SolidColorBrush(Palette.TextFaint),
                Margin = new Thickness(20, 2, 0, 0)
            });
        return stack;
    }

    private FrameworkElement Header(string text) => new TextBlock
    {
        Text = text, FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(0, 4, 0, 6),
        Foreground = new SolidColorBrush(Palette.TextSecondary)
    };

    private StackPanel SectionPanel() => new() { Margin = new Thickness(16) };
    private FrameworkElement Scroll(FrameworkElement inner) =>
        new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = inner };
}
