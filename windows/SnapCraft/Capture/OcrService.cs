using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace SnapCraft.Capture;

/// <summary>On-device OCR via the built-in Windows.Media.Ocr engine.</summary>
public static class OcrService
{
    public static bool IsAvailable => OcrEngine.TryCreateFromUserProfileLanguages() != null;

    public static async Task<string> RecognizeAsync(BitmapSource source)
    {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine == null) return "";

        var scaled = ClampToMaxDimension(source, (int)OcrEngine.MaxImageDimension);
        var png = EncodePng(scaled);

        using var ras = new InMemoryRandomAccessStream();
        using (var dw = new DataWriter(ras))
        {
            dw.WriteBytes(png);
            await dw.StoreAsync();
            await dw.FlushAsync();
            dw.DetachStream();
        }
        ras.Seek(0);

        var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(ras);
        using var softwareBitmap = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);

        var result = await engine.RecognizeAsync(softwareBitmap);
        return result.Text ?? "";
    }

    private static BitmapSource ClampToMaxDimension(BitmapSource src, int max)
    {
        int longest = Math.Max(src.PixelWidth, src.PixelHeight);
        if (longest <= max) return src;
        double scale = (double)max / longest;
        var t = new TransformedBitmap(src, new ScaleTransform(scale, scale));
        t.Freeze();
        return t;
    }

    private static byte[] EncodePng(BitmapSource src)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(src));
        using var ms = new MemoryStream();
        encoder.Save(ms);
        return ms.ToArray();
    }
}
