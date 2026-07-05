using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SnapCraft.Models;

namespace SnapCraft.Settings;

/// <summary>Click to record; captures the next key press with modifiers.</summary>
public sealed class ShortcutRecorderButton : Button
{
    private KeyCombo _value;
    public KeyCombo Value
    {
        get => _value;
        set { _value = value; Refresh(); ValueChanged?.Invoke(); }
    }

    public event Action? ValueChanged;

    private bool _recording;

    public ShortcutRecorderButton(KeyCombo initial)
    {
        _value = initial;
        MinWidth = 160;
        Padding = new Thickness(10, 4, 10, 4);
        Focusable = true;
        Cursor = Cursors.Hand;
        BorderBrush = new SolidColorBrush(Theme.Palette.Border);
        Background = new SolidColorBrush(Theme.Palette.Surface);
        Refresh();
        Click += (_, _) => BeginRecord();
        PreviewKeyDown += OnPreviewKey;
        LostKeyboardFocus += (_, _) => { if (_recording) { _recording = false; Refresh(); } };
    }

    private void BeginRecord()
    {
        _recording = true;
        Refresh();
        Focus();
    }

    private void OnPreviewKey(object s, KeyEventArgs e)
    {
        if (!_recording) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape) { _recording = false; Refresh(); e.Handled = true; return; }
        // Ignore pure modifier keydowns.
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) { e.Handled = true; return; }

        var mods = Keyboard.Modifiers;
        Value = new KeyCombo(mods, key);
        _recording = false;
        Refresh();
        e.Handled = true;
    }

    private void Refresh() =>
        Content = _recording ? "Press keys… (Esc to cancel)" : _value.Display();
}
