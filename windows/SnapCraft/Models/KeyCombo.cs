using System.Text;
using System.Text.Json.Serialization;
using System.Windows.Input;

namespace SnapCraft.Models;

/// <summary>A modifier + key combination, used for both global hot keys and display.</summary>
public sealed class KeyCombo : IEquatable<KeyCombo>
{
    public ModifierKeys Modifiers { get; set; }
    public Key Key { get; set; }

    public KeyCombo() { }

    public KeyCombo(ModifierKeys modifiers, Key key)
    {
        Modifiers = modifiers;
        Key = key;
    }

    [JsonIgnore]
    public bool IsEmpty => Key == Key.None;

    // Win32 modifier flags for RegisterHotKey.
    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_WIN = 0x0008;
    private const uint MOD_NOREPEAT = 0x4000;

    [JsonIgnore]
    public uint Win32Modifiers
    {
        get
        {
            uint m = MOD_NOREPEAT;
            if (Modifiers.HasFlag(ModifierKeys.Alt)) m |= MOD_ALT;
            if (Modifiers.HasFlag(ModifierKeys.Control)) m |= MOD_CONTROL;
            if (Modifiers.HasFlag(ModifierKeys.Shift)) m |= MOD_SHIFT;
            if (Modifiers.HasFlag(ModifierKeys.Windows)) m |= MOD_WIN;
            return m;
        }
    }

    [JsonIgnore]
    public uint Win32VirtualKey => (uint)KeyInterop.VirtualKeyFromKey(Key);

    public string Display()
    {
        if (IsEmpty) return "—";
        var sb = new StringBuilder();
        if (Modifiers.HasFlag(ModifierKeys.Control)) sb.Append("Ctrl+");
        if (Modifiers.HasFlag(ModifierKeys.Alt)) sb.Append("Alt+");
        if (Modifiers.HasFlag(ModifierKeys.Shift)) sb.Append("Shift+");
        if (Modifiers.HasFlag(ModifierKeys.Windows)) sb.Append("Win+");
        sb.Append(KeyName(Key));
        return sb.ToString();
    }

    private static string KeyName(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((int)(key - Key.D0)).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => "Num" + (int)(key - Key.NumPad0),
        Key.Return => "Enter",
        Key.Prior => "PageUp",
        Key.Next => "PageDown",
        _ => key.ToString()
    };

    public bool Equals(KeyCombo? other) =>
        other is not null && other.Modifiers == Modifiers && other.Key == Key;

    public override bool Equals(object? obj) => Equals(obj as KeyCombo);
    public override int GetHashCode() => HashCode.Combine(Modifiers, Key);
    public override string ToString() => Display();
}
