using System.Windows;
using System.Windows.Interop;
using SnapCraft.Interop;
using SnapCraft.Models;

namespace SnapCraft.Capture;

/// <summary>Registers system-wide hot keys via a hidden message window.</summary>
public sealed class HotKeyManager : IDisposable
{
    private readonly HwndSource _source;
    private readonly Dictionary<int, Action> _actions = new();
    private readonly List<int> _registered = new();
    private int _nextId = 0xB000;

    public HotKeyManager()
    {
        var parameters = new HwndSourceParameters("SnapCraftHotKeyWindow")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ParentWindow = new IntPtr(-3) // HWND_MESSAGE
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    /// <summary>Register a hot key. Returns false if the combo is empty or the OS refused it.</summary>
    public bool Register(KeyCombo combo, Action onPressed)
    {
        if (combo.IsEmpty) return false;
        int id = _nextId++;
        if (!NativeMethods.RegisterHotKey(_source.Handle, id, combo.Win32Modifiers, combo.Win32VirtualKey))
            return false;
        _actions[id] = onPressed;
        _registered.Add(id);
        return true;
    }

    public void UnregisterAll()
    {
        foreach (var id in _registered)
            NativeMethods.UnregisterHotKey(_source.Handle, id);
        _registered.Clear();
        _actions.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && _actions.TryGetValue((int)wParam, out var action))
        {
            handled = true;
            action();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}
