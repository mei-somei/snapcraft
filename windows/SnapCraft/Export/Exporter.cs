using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using SnapCraft.Models;

namespace SnapCraft.Export;

public enum ExportResult { Copied, Saved, Cancelled, Failed }

public sealed record ExportOutcome(ExportResult Result, string? Path = null, string? Error = null);

/// <summary>Composites annotations + image to bytes and delivers them to the clipboard or disk.</summary>
public static class Exporter
{
    public static ExportOutcome CopyToClipboard(BitmapSource composited)
    {
        try
        {
            Clipboard.SetImage(composited);
            return new ExportOutcome(ExportResult.Copied);
        }
        catch (Exception ex)
        {
            return new ExportOutcome(ExportResult.Failed, Error: ex.Message);
        }
    }

    public static ExportOutcome SaveAuto(BitmapSource composited, AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(settings.SaveFolder);
            string ext = ExtensionFor(settings.FileFormat);
            string name = $"SnapCraft {DateTime.Now:yyyy-MM-dd HHmmss}.{ext}";
            string path = Path.Combine(settings.SaveFolder, name);
            WriteEncoded(composited, path, settings.FileFormat);
            return new ExportOutcome(ExportResult.Saved, path);
        }
        catch (Exception ex)
        {
            return new ExportOutcome(ExportResult.Failed, Error: ex.Message);
        }
    }

    public static ExportOutcome SaveAs(BitmapSource composited, AppSettings settings)
    {
        var dlg = new SaveFileDialog
        {
            Filter = "PNG image (*.png)|*.png|JPEG image (*.jpg)|*.jpg;*.jpeg|TIFF image (*.tif)|*.tif;*.tiff",
            FilterIndex = settings.FileFormat switch { FileFormat.Jpeg => 2, FileFormat.Tiff => 3, _ => 1 },
            FileName = $"SnapCraft {DateTime.Now:yyyy-MM-dd HHmmss}",
            InitialDirectory = Directory.Exists(settings.SaveFolder) ? settings.SaveFolder : AppSettings.DefaultSaveFolder()
        };
        if (dlg.ShowDialog() != true) return new ExportOutcome(ExportResult.Cancelled);

        var fmt = FormatFromPath(dlg.FileName);
        try
        {
            WriteEncoded(composited, dlg.FileName, fmt);
            return new ExportOutcome(ExportResult.Saved, dlg.FileName);
        }
        catch (Exception ex)
        {
            return new ExportOutcome(ExportResult.Failed, Error: ex.Message);
        }
    }

    private static void WriteEncoded(BitmapSource src, string path, FileFormat fmt)
    {
        BitmapEncoder encoder = fmt switch
        {
            FileFormat.Jpeg => new JpegBitmapEncoder { QualityLevel = 92 },
            FileFormat.Tiff => new TiffBitmapEncoder(),
            _ => new PngBitmapEncoder()
        };
        encoder.Frames.Add(BitmapFrame.Create(src));
        using var fs = File.Create(path);
        encoder.Save(fs);
    }

    private static string ExtensionFor(FileFormat f) => f switch
    {
        FileFormat.Jpeg => "jpg",
        FileFormat.Tiff => "tif",
        _ => "png"
    };

    private static FileFormat FormatFromPath(string path) =>
        Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => FileFormat.Jpeg,
            ".tif" or ".tiff" => FileFormat.Tiff,
            _ => FileFormat.Png
        };
}
