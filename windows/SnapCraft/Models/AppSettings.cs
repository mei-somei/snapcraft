using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows.Input;

namespace SnapCraft.Models;

public enum FileFormat { Png, Jpeg, Tiff }
public enum ThemeMode { Light, Dark, Auto }

/// <summary>User preferences, persisted as JSON under %AppData%\SnapCraft.</summary>
public sealed class AppSettings
{
    // --- Capture shortcuts ---
    public KeyCombo FullscreenHotKey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.D3);
    public KeyCombo RegionHotKey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.D4);
    public KeyCombo WindowHotKey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.D5);
    public KeyCombo PinLastHotKey { get; set; } = new(ModifierKeys.Control | ModifierKeys.Alt, Key.P);

    // --- Saving ---
    public string SaveFolder { get; set; } = DefaultSaveFolder();
    public FileFormat FileFormat { get; set; } = FileFormat.Png;
    public bool CopyToClipboard { get; set; } = true;

    // --- Behavior ---
    public bool LaunchAtLogin { get; set; } = false;
    public bool ShowTrayIcon { get; set; } = true;
    public bool PlayCaptureSound { get; set; } = true;

    // --- Appearance ---
    public ThemeMode Theme { get; set; } = ThemeMode.Light;
    public Accent Accent { get; set; } = Accent.SignalRed;

    // ------------------------------------------------------------------

    [JsonIgnore]
    public static string ConfigDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SnapCraft");

    [JsonIgnore]
    public static string ConfigPath => Path.Combine(ConfigDir, "settings.json");

    public static string DefaultSaveFolder() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "SnapCraft");

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                var s = JsonSerializer.Deserialize<AppSettings>(json, Options);
                if (s != null) return s;
            }
        }
        catch { /* fall through to defaults */ }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, Options));
        }
        catch { /* best-effort */ }
    }
}
