using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OpenCodeSkin.Core;

/// <summary>Un fond prêt à être utilisé par l'aperçu et par l'injection CSS.</summary>
public sealed record WallpaperSlide(ImageSource? Preview, string? DataUri, string? Error, string? VideoPath = null);

/// <summary>
/// Charge les images de fond d'écran, les redimensionne si nécessaire puis les
/// transforme en data URI utilisable directement dans le CSS d'OpenCode.
/// Les vidéos sont servies par <see cref="WallpaperMediaServer"/>.
/// </summary>
public static class WallpaperService
{
    public const string FileFilter =
        "Images et vidéos|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif;*.mp4;*.m4v;*.webm;*.mov;*.ogv|" +
        "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif|" +
        "Vidéos|*.mp4;*.m4v;*.webm;*.mov;*.ogv|Tous les fichiers|*.*";

    private const long MaxInlineBytes = 2_500_000;
    private const int MaxEncodedEdge = 2560;
    private const int PreviewWidth = 1000;

    public static bool IsSupported(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".gif"
            or ".mp4" or ".m4v" or ".webm" or ".mov" or ".ogv";
    }

    public static bool IsVideo(string path)
        => Path.GetExtension(path).ToLowerInvariant()
            is ".mp4" or ".m4v" or ".webm" or ".mov" or ".ogv";

    public static WallpaperSlide Prepare(string path)
    {
        try
        {
            if (!File.Exists(path))
                return new WallpaperSlide(null, null, "Fichier introuvable.");

            if (IsVideo(path))
                return new WallpaperSlide(null, null, null, path);

            var bytes = ReadImageBytes(path, out var mime);
            var dataUri = "data:" + mime + ";base64," + Convert.ToBase64String(bytes);
            var preview = LoadPreview(path);
            return new WallpaperSlide(preview, dataUri, null);
        }
        catch (Exception ex)
        {
            return new WallpaperSlide(null, null, ex.Message);
        }
    }

    public static ImageSource? LoadPreview(string path) => LoadAtWidth(path, PreviewWidth);

    public static ImageSource? LoadThumbnail(string path) => LoadAtWidth(path, 240);

    private static ImageSource? LoadAtWidth(string path, int width)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.PreservePixelFormat;
            bmp.DecodePixelWidth = width;
            bmp.StreamSource = stream;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private static byte[] ReadImageBytes(string path, out string mime)
    {
        var info = new FileInfo(path);
        var ext = info.Extension.ToLowerInvariant();
        mime = MimeFor(ext);

        // Les petits fichiers sont envoyés tels quels.
        if (info.Length <= MaxInlineBytes)
        {
            return File.ReadAllBytes(path);
        }

        // Les photos trop lourdes sont réduites : le CSS reste réactif et
        // l'image conserve une qualité suffisante pour un fond d'écran.
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            var scale = Math.Min(1.0, MaxEncodedEdge / (double)Math.Max(frame.PixelWidth, frame.PixelHeight));

            BitmapSource source = frame;
            if (scale < 0.999)
            {
                var resized = new TransformedBitmap(frame, new ScaleTransform(scale, scale));
                resized.Freeze();
                source = resized;
            }

            var encoder = new JpegBitmapEncoder { QualityLevel = 88 };
            encoder.Frames.Add(BitmapFrame.Create(source));
            using var output = new MemoryStream();
            encoder.Save(output);
            mime = "image/jpeg";
            return output.ToArray();
        }
        catch
        {
            // Décodeur indisponible (webp exotique…) : on garde l'original.
            return File.ReadAllBytes(path);
        }
    }

    private static string MimeFor(string ext) => ext switch
    {
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".bmp" => "image/bmp",
        ".gif" => "image/gif",
        _ => "image/jpeg",
    };
}
