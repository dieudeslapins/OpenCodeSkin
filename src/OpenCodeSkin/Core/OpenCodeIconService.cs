using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;

namespace OpenCodeSkin.Core;

/// <summary>
/// Remplace l'icône d'OpenCode Desktop : copie une icône multi-tailles dans
/// resources\icons\icon.ico (lue par OpenCode au démarrage), met à jour les
/// raccourcis Windows d'OpenCode et l'applique à chaud aux fenêtres ouvertes.
/// La restauration remet tout dans l'état d'origine.
/// </summary>
public sealed class OpenCodeIconService : IDisposable
{
    private static readonly int[] IconSizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };

    private const uint ImageIcon = 1;
    private const uint LrLoadFromFile = 0x0010;
    private const uint LrDefaultSize = 0x0040;
    private const uint WmSetIcon = 0x0080;
    private const uint WmGetIcon = 0x007F;
    private const int IconSmall = 0;
    private const int IconBig = 1;
    private const uint SmtoAbortIfHung = 0x0002;
    private const int SmCxIcon = 11;
    private const int SmCyIcon = 12;
    private const int SmCxSmIcon = 49;
    private const int SmCySmIcon = 50;
    private const int ShcneAssocChanged = 0x08000000;
    private const uint ShcnfIdList = 0x0000;

    private readonly object _gate = new();
    private IntPtr _big;
    private IntPtr _small;
    private string _customPath = "";
    private long _customStamp;
    private IntPtr _origBig;
    private IntPtr _origSmall;

    public static string StoredIconPath => Path.Combine(AppPaths.DataDir, "opencode-icon.ico");
    public static string BackupIconPath => Path.Combine(AppPaths.DataDir, "opencode-icon-orig.ico");
    public static string ShortcutsStatePath => Path.Combine(AppPaths.DataDir, "opencode-icon-shortcuts.json");

    public const string FileFilter =
        "Icônes et images (*.ico;*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.ico;*.png;*.jpg;*.jpeg;*.bmp;*.gif|" +
        "Icônes (*.ico)|*.ico|" +
        "Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif";

    public static string TargetIconPath(string appDir) =>
        Path.Combine(appDir, "resources", "icons", "icon.ico");

    private static string TargetForExe(string exePath)
    {
        try
        {
            var dir = Path.GetDirectoryName(exePath);
            return string.IsNullOrWhiteSpace(dir) ? "" : TargetIconPath(dir);
        }
        catch
        {
            return "";
        }
    }

    public static bool Supports(string path)
    {
        var ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
        return ext is ".ico" or ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif";
    }

    // ------------------------------------------------------------------ conversion

    /// <summary>Convertit l'image choisie en .ico multi-tailles (16 à 256 px).</summary>
    public static bool TryBuildIcon(string sourcePath, out string error)
    {
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            {
                error = "Fichier introuvable";
                return false;
            }
            if (!Supports(sourcePath))
            {
                error = "Format non pris en charge (ICO, PNG, JPG, BMP ou GIF)";
                return false;
            }

            var frame = LoadLargestFrame(sourcePath);
            if (frame == null)
            {
                error = "Image illisible ou format non pris en charge";
                return false;
            }

            var safe = ToPbgra32(frame);
            using var pngStream = new MemoryStream();
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(safe));
            encoder.Save(pngStream);
            pngStream.Position = 0;

            using var source = new Drawing.Bitmap(pngStream);
            if (source.Width < 1 || source.Height < 1)
            {
                error = "Image vide";
                return false;
            }

            var frames = new List<(int Size, byte[] Data)>();
            foreach (var size in IconSizes)
            {
                frames.Add((size, RenderPng(source, size)));
            }

            var icoBytes = BuildIco(frames);
            Directory.CreateDirectory(AppPaths.DataDir);
            var temp = StoredIconPath + ".tmp";
            File.WriteAllBytes(temp, icoBytes);
            File.Move(temp, StoredIconPath, overwrite: true);
            return true;
        }
        catch (Exception ex)
        {
            error = "Conversion impossible : " + ex.Message;
            return false;
        }
    }

    private static BitmapSource? LoadLargestFrame(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext == ".ico")
        {
            var decoder = new IconBitmapDecoder(
                fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            BitmapFrame? best = null;
            foreach (var frame in decoder.Frames)
            {
                if (best == null ||
                    (long)frame.PixelWidth * frame.PixelHeight > (long)best.PixelWidth * best.PixelHeight)
                {
                    best = frame;
                }
            }
            return best;
        }
        var imageDecoder = BitmapDecoder.Create(
            fs, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        return imageDecoder.Frames.Count > 0 ? imageDecoder.Frames[0] : null;
    }

    private static BitmapSource ToPbgra32(BitmapSource source)
    {
        if (source.Format == PixelFormats.Pbgra32)
        {
            var copy = source.Clone();
            copy.Freeze();
            return copy;
        }
        var converted = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
        converted.Freeze();
        return converted;
    }

    private static byte[] RenderPng(Drawing.Bitmap source, int size)
    {
        using var bitmap = new Drawing.Bitmap(size, size, Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Drawing.Graphics.FromImage(bitmap))
        {
            g.Clear(Drawing.Color.Transparent);
            g.CompositingMode = Drawing.Drawing2D.CompositingMode.SourceOver;
            g.InterpolationMode = Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.HighQuality;
            g.PixelOffsetMode = Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.CompositingQuality = Drawing.Drawing2D.CompositingQuality.HighQuality;

            var scale = Math.Min((double)size / source.Width, (double)size / source.Height);
            var w = Math.Max(1, (int)Math.Round(source.Width * scale));
            var h = Math.Max(1, (int)Math.Round(source.Height * scale));
            using var attributes = new Drawing.Imaging.ImageAttributes();
            attributes.SetWrapMode(Drawing.Drawing2D.WrapMode.TileFlipXY);
            g.DrawImage(source,
                new Drawing.Rectangle((size - w) / 2, (size - h) / 2, w, h),
                0, 0, source.Width, source.Height, Drawing.GraphicsUnit.Pixel, attributes);
        }
        using var ms = new MemoryStream();
        bitmap.Save(ms, Drawing.Imaging.ImageFormat.Png);
        return ms.ToArray();
    }

    private static byte[] BuildIco(List<(int Size, byte[] Data)> frames)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0); // reserved
        writer.Write((ushort)1); // type icone
        writer.Write((ushort)frames.Count);

        var offset = 6 + 16 * frames.Count;
        foreach (var (size, data) in frames)
        {
            writer.Write((byte)(size >= 256 ? 0 : size));
            writer.Write((byte)(size >= 256 ? 0 : size));
            writer.Write((byte)0); // palette
            writer.Write((byte)0); // reserve
            writer.Write((ushort)1); // plans
            writer.Write((ushort)32); // bits par pixel
            writer.Write((uint)data.Length);
            writer.Write((uint)offset);
            offset += data.Length;
        }
        foreach (var (_, data) in frames)
        {
            writer.Write(data);
        }
        writer.Flush();
        return stream.ToArray();
    }

    /// <summary>Charge un aperçu pour l'interface (plus grande image, détachée du fichier).</summary>
    public static ImageSource? LoadPreview(string path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
            var frame = LoadLargestFrame(path);
            if (frame == null) return null;
            var safe = ToPbgra32(frame);
            using var ms = new MemoryStream();
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(safe));
            encoder.Save(ms);
            ms.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = ms;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Icône d'origine extraite de OpenCode.exe (aperçu quand aucune personnalisation).</summary>
    public static ImageSource? LoadExeIconPreview(string exePath)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath)) return null;
            using var icon = Drawing.Icon.ExtractAssociatedIcon(exePath);
            if (icon == null) return null;
            using var bitmap = icon.ToBitmap();
            using var ms = new MemoryStream();
            bitmap.Save(ms, Drawing.Imaging.ImageFormat.Png);
            ms.Position = 0;
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = ms;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    // ------------------------------------------------------------------ application

    /// <summary>
    /// Applique l'icône enregistrée (<see cref="StoredIconPath"/>) à OpenCode :
    /// fichier resources\icons\icon.ico, raccourcis puis fenêtres ouvertes.
    /// </summary>
    public (bool Ok, string Message) Apply(string exePath, bool updateShortcuts)
    {
        lock (_gate)
        {
            try
            {
                var stored = StoredIconPath;
                if (!File.Exists(stored))
                {
                    return (false, "Icône personnalisée introuvable — choisis une nouvelle icône");
                }
                if (string.IsNullOrWhiteSpace(exePath))
                {
                    return (false, "OpenCode Desktop introuvable");
                }

                var target = TargetForExe(exePath);
                if (string.IsNullOrWhiteSpace(target))
                {
                    return (false, "OpenCode Desktop introuvable");
                }
                var iconDir = Path.GetDirectoryName(target)!;
                Directory.CreateDirectory(iconDir);

                if (File.Exists(target) && !File.Exists(BackupIconPath))
                {
                    File.Copy(target, BackupIconPath, overwrite: false);
                }
                if (!FilesEqual(stored, target))
                {
                    File.Copy(stored, target, overwrite: true);
                }

                var shortcutsUpdated = 0;
                var shortcutNote = "";
                if (updateShortcuts)
                {
                    var result = RunSta(() => UpdateShortcutsImpl(exePath, target));
                    shortcutsUpdated = result.Updated;
                    shortcutNote = result.Note;
                }

                EnsureCustomIconsLocked(stored, out var oldBig, out var oldSmall);
                if (_big != IntPtr.Zero)
                {
                    SetIconsOnOpenCodeWindows(_big, _small, onlyIfDifferent: true);
                }
                DestroyOldCustom(oldBig, oldSmall, _big, _small);
                NotifyShellChanged();

                var message = shortcutsUpdated > 0
                    ? "Icône d'OpenCode appliquée (" + shortcutsUpdated + " raccourci" +
                      (shortcutsUpdated > 1 ? "s" : "") + " mis à jour)"
                    : "Icône d'OpenCode appliquée aux fenêtres";
                if (!string.IsNullOrEmpty(shortcutNote)) message += " · " + shortcutNote;
                return (true, message);
            }
            catch (Exception ex)
            {
                return (false, "Icône non appliquée : " + ex.Message);
            }
        }
    }

    /// <summary>
    /// Entretien léger appelé en boucle : rétablit le fichier d'icône s'il a
    /// disparu et applique l'icône aux nouvelles fenêtres d'OpenCode.
    /// </summary>
    public void ApplyToWindowsIfNeeded(string exePath)
    {
        lock (_gate)
        {
            try
            {
                var stored = StoredIconPath;
                if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(stored)) return;

                var target = TargetForExe(exePath);
                if (string.IsNullOrWhiteSpace(target)) return;
                if (!File.Exists(target))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    File.Copy(stored, target, overwrite: true);
                    NotifyShellChanged();
                }

                EnsureCustomIconsLocked(stored, out var oldBig, out var oldSmall);
                if (_big != IntPtr.Zero)
                {
                    SetIconsOnOpenCodeWindows(_big, _small, onlyIfDifferent: true);
                }
                DestroyOldCustom(oldBig, oldSmall, _big, _small);
            }
            catch
            {
                // entretien facultatif : ne doit jamais gêner l'application
            }
        }
    }

    /// <summary>Rétablit l'icône d'origine d'OpenCode (fichier, raccourcis et fenêtres).</summary>
    public (bool Ok, string Message) Restore(string? exePath)
    {
        lock (_gate)
        {
            try
            {
                var restoredShortcuts = 0;
                var shortcutNote = "";
                var shortcutResult = RunSta(RestoreShortcutsImpl);
                restoredShortcuts = shortcutResult.Updated;
                shortcutNote = shortcutResult.Note;

                var removedFile = false;
                if (!string.IsNullOrWhiteSpace(exePath))
                {
                    var target = TargetForExe(exePath);
                    if (File.Exists(target))
                    {
                        if (File.Exists(BackupIconPath))
                        {
                            File.Copy(BackupIconPath, target, overwrite: true);
                            try { File.Delete(BackupIconPath); } catch { /* ignore */ }
                        }
                        else
                        {
                            File.Delete(target);
                            try
                            {
                                var dir = Path.GetDirectoryName(target);
                                if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir) &&
                                    !Directory.EnumerateFileSystemEntries(dir).Any())
                                {
                                    Directory.Delete(dir);
                                }
                            }
                            catch
                            {
                                // dossier non vide ou déjà supprimé
                            }
                        }
                        removedFile = true;
                    }
                    else if (File.Exists(BackupIconPath))
                    {
                        try { File.Delete(BackupIconPath); } catch { /* ignore */ }
                    }

                    RestoreWindowsLocked(exePath);
                }

                NotifyShellChanged();
                var changed = removedFile || restoredShortcuts > 0;
                var message = changed ? "Icône d'origine d'OpenCode rétablie" : "L'icône d'origine est déjà en place";
                if (restoredShortcuts > 0)
                {
                    message += " (" + restoredShortcuts + " raccourci" +
                               (restoredShortcuts > 1 ? "s" : "") + ")";
                }
                if (!string.IsNullOrEmpty(shortcutNote)) message += " · " + shortcutNote;
                return (true, message);
            }
            catch (Exception ex)
            {
                return (false, "Restauration impossible : " + ex.Message);
            }
        }
    }

    public static bool IsCustomized(string? exePath)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(exePath) && File.Exists(TargetForExe(exePath))) return true;
            if (File.Exists(BackupIconPath)) return true;
            if (File.Exists(ShortcutsStatePath))
            {
                return LoadShortcutMap().Count > 0;
            }
        }
        catch
        {
            // état illisible : considéré comme non personnalisé
        }
        return false;
    }

    // ------------------------------------------------------------------ raccourcis

    private sealed record ShortcutResult(int Updated, string Note);

    private static ShortcutResult UpdateShortcutsImpl(string exePath, string iconPath)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) return new ShortcutResult(0, "WScript.Shell indisponible");
        dynamic? shell;
        try { shell = Activator.CreateInstance(shellType); }
        catch { return new ShortcutResult(0, "WScript.Shell indisponible"); }
        if (shell == null) return new ShortcutResult(0, "WScript.Shell indisponible");

        var saved = LoadShortcutMap();
        var updated = 0;
        var failed = 0;
        var desired = iconPath + ",0";
        try
        {
            foreach (var lnk in EnumerateShortcuts())
            {
                dynamic? link = null;
                try
                {
                    link = shell.CreateShortcut(lnk);
                    string target = "";
                    try { target = link.TargetPath as string ?? ""; } catch { target = ""; }
                    if (string.IsNullOrWhiteSpace(target)) continue;
                    if (!string.Equals(Path.GetFullPath(target), exePath, StringComparison.OrdinalIgnoreCase)) continue;

                    string current = "";
                    try { current = link.IconLocation as string ?? ""; } catch { current = ""; }
                    if (!saved.ContainsKey(lnk))
                    {
                        saved[lnk] = string.IsNullOrWhiteSpace(current) ? ",0" : current;
                    }
                    if (!string.Equals(current, desired, StringComparison.OrdinalIgnoreCase))
                    {
                        link.IconLocation = desired;
                        link.Save();
                        updated++;
                    }
                }
                catch
                {
                    failed++;
                }
                finally
                {
                    if (link != null)
                    {
                        try { Marshal.FinalReleaseComObject(link); } catch { /* ignore */ }
                    }
                }
            }
        }
        finally
        {
            try { Marshal.FinalReleaseComObject(shell); } catch { /* ignore */ }
        }
        SaveShortcutMap(saved);
        return new ShortcutResult(updated, failed > 0 ? failed + " raccourci(s) ignoré(s)" : "");
    }

    private static ShortcutResult RestoreShortcutsImpl()
    {
        var saved = LoadShortcutMap();
        if (saved.Count == 0)
        {
            try { if (File.Exists(ShortcutsStatePath)) File.Delete(ShortcutsStatePath); } catch { /* ignore */ }
            return new ShortcutResult(0, "");
        }
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) return new ShortcutResult(0, "WScript.Shell indisponible");
        dynamic? shell;
        try { shell = Activator.CreateInstance(shellType); }
        catch { return new ShortcutResult(0, "WScript.Shell indisponible"); }
        if (shell == null) return new ShortcutResult(0, "WScript.Shell indisponible");

        var restored = 0;
        var failed = 0;
        try
        {
            foreach (var (lnk, original) in saved)
            {
                if (!File.Exists(lnk)) continue;
                dynamic? link = null;
                try
                {
                    link = shell.CreateShortcut(lnk);
                    var icon = string.IsNullOrWhiteSpace(original) ? ",0" : original;
                    link.IconLocation = icon;
                    link.Save();
                    restored++;
                }
                catch
                {
                    failed++;
                }
                finally
                {
                    if (link != null)
                    {
                        try { Marshal.FinalReleaseComObject(link); } catch { /* ignore */ }
                    }
                }
            }
        }
        finally
        {
            try { Marshal.FinalReleaseComObject(shell); } catch { /* ignore */ }
            try { File.Delete(ShortcutsStatePath); } catch { /* ignore */ }
        }
        return new ShortcutResult(restored, failed > 0 ? failed + " raccourci(s) ignoré(s)" : "");
    }

    private static Dictionary<string, string> LoadShortcutMap()
    {
        try
        {
            if (!File.Exists(ShortcutsStatePath)) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ShortcutsStatePath));
            return map != null
                ? new Dictionary<string, string>(map, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static void SaveShortcutMap(Dictionary<string, string> map)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            if (map.Count == 0)
            {
                if (File.Exists(ShortcutsStatePath)) File.Delete(ShortcutsStatePath);
                return;
            }
            File.WriteAllText(ShortcutsStatePath,
                JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // l'état des raccourcis est facultatif
        }
    }

    private static IEnumerable<string> EnumerateShortcuts()
    {
        var roots = new List<(string Dir, bool Recursive)>();
        void Add(string dir, bool recursive)
        {
            if (!string.IsNullOrWhiteSpace(dir)) roots.Add((dir, recursive));
        }

        Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), false);
        Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), false);
        Add(Environment.GetFolderPath(Environment.SpecialFolder.Programs), true);
        Add(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), true);
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        Add(Path.Combine(appData, "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar"), true);
        Add(Path.Combine(appData, "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "StartMenu"), true);
        Add(Path.Combine(appData, "Microsoft", "Windows", "Start Menu"), false);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (root, recursive) in roots)
        {
            foreach (var file in SafeEnumerate(root, recursive))
            {
                string full;
                try { full = Path.GetFullPath(file); } catch { full = file; }
                if (!seen.Add(full)) continue;
                yield return full;
            }
        }
    }

    private static IEnumerable<string> SafeEnumerate(string dir, bool recursive)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) yield break;
        var stack = new Stack<(string Dir, bool Recursive)>();
        stack.Push((dir, recursive));
        while (stack.Count > 0)
        {
            var (current, rec) = stack.Pop();
            string[] files;
            try { files = Directory.GetFiles(current, "*.lnk"); }
            catch { files = Array.Empty<string>(); }
            foreach (var file in files) yield return file;
            if (!rec) continue;
            string[] subdirs;
            try { subdirs = Directory.GetDirectories(current); }
            catch { subdirs = Array.Empty<string>(); }
            foreach (var sub in subdirs) stack.Push((sub, true));
        }
    }

    // ------------------------------------------------------------------ fenetres

    private void EnsureCustomIconsLocked(string iconPath, out IntPtr oldBig, out IntPtr oldSmall)
    {
        oldBig = IntPtr.Zero;
        oldSmall = IntPtr.Zero;
        var info = new FileInfo(iconPath);
        if (!info.Exists) return;
        var stamp = info.LastWriteTimeUtc.Ticks ^ info.Length;
        if (_big != IntPtr.Zero && string.Equals(_customPath, iconPath, StringComparison.OrdinalIgnoreCase) &&
            _customStamp == stamp)
        {
            return;
        }

        var cx = Math.Max(1, GetSystemMetrics(SmCxIcon));
        var cy = Math.Max(1, GetSystemMetrics(SmCyIcon));
        var sx = Math.Max(1, GetSystemMetrics(SmCxSmIcon));
        var sy = Math.Max(1, GetSystemMetrics(SmCySmIcon));

        var big = LoadImage(IntPtr.Zero, iconPath, ImageIcon, cx, cy, LrLoadFromFile);
        if (big == IntPtr.Zero)
        {
            big = LoadImage(IntPtr.Zero, iconPath, ImageIcon, 0, 0, LrLoadFromFile | LrDefaultSize);
        }
        var small = LoadImage(IntPtr.Zero, iconPath, ImageIcon, sx, sy, LrLoadFromFile);
        if (small == IntPtr.Zero)
        {
            small = LoadImage(IntPtr.Zero, iconPath, ImageIcon, 0, 0, LrLoadFromFile | LrDefaultSize);
        }
        if (big == IntPtr.Zero) big = small;
        if (small == IntPtr.Zero) small = big;
        if (big == IntPtr.Zero) return;

        oldBig = _big;
        oldSmall = _small;
        _big = big;
        _small = small;
        _customPath = iconPath;
        _customStamp = stamp;
    }

    private void DestroyOldCustom(IntPtr oldBig, IntPtr oldSmall, IntPtr keepBig, IntPtr keepSmall)
    {
        if (oldBig != IntPtr.Zero && oldBig != keepBig && oldBig != keepSmall) DestroyIcon(oldBig);
        if (oldSmall != IntPtr.Zero && oldSmall != oldBig && oldSmall != keepBig && oldSmall != keepSmall)
        {
            DestroyIcon(oldSmall);
        }
    }

    private void RestoreWindowsLocked(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath)) return;
        if (_origBig == IntPtr.Zero)
        {
            try
            {
                if (ExtractIconEx(exePath, 0, out var big, out var small, 1) > 0)
                {
                    _origBig = big;
                    _origSmall = small != IntPtr.Zero ? small : big;
                }
            }
            catch
            {
                // extraction impossible : on laisse l'icône système
            }
        }
        if (_origBig != IntPtr.Zero)
        {
            SetIconsOnOpenCodeWindows(_origBig, _origSmall, onlyIfDifferent: false);
        }
        var bigCustom = _big;
        var smallCustom = _small;
        _big = IntPtr.Zero;
        _small = IntPtr.Zero;
        _customPath = "";
        _customStamp = 0;
        if (bigCustom != IntPtr.Zero) DestroyIcon(bigCustom);
        if (smallCustom != IntPtr.Zero && smallCustom != bigCustom) DestroyIcon(smallCustom);
    }

    private static int SetIconsOnOpenCodeWindows(IntPtr big, IntPtr small, bool onlyIfDifferent)
    {
        HashSet<uint> pids;
        try
        {
            pids = Process.GetProcessesByName("OpenCode")
                .Select(p =>
                {
                    var id = (uint)p.Id;
                    p.Dispose();
                    return id;
                })
                .ToHashSet();
        }
        catch
        {
            return 0;
        }
        if (pids.Count == 0) return 0;

        var changed = 0;
        EnumWindows((hwnd, _) =>
        {
            try
            {
                GetWindowThreadProcessId(hwnd, out var pid);
                if (!pids.Contains(pid)) return true;

                if (big != IntPtr.Zero)
                {
                    if (!onlyIfDifferent || SendMessage(hwnd, WmGetIcon, new IntPtr(IconBig), IntPtr.Zero) != big)
                    {
                        SendMessageTimeout(hwnd, WmSetIcon, new IntPtr(IconBig), big, SmtoAbortIfHung, 500, out _);
                        changed++;
                    }
                }
                if (small != IntPtr.Zero)
                {
                    if (!onlyIfDifferent || SendMessage(hwnd, WmGetIcon, new IntPtr(IconSmall), IntPtr.Zero) != small)
                    {
                        SendMessageTimeout(hwnd, WmSetIcon, new IntPtr(IconSmall), small, SmtoAbortIfHung, 500, out _);
                        changed++;
                    }
                }
            }
            catch
            {
                // fenêtre en cours de fermeture
            }
            return true;
        }, IntPtr.Zero);
        return changed;
    }

    private static void NotifyShellChanged()
    {
        try { SHChangeNotify(ShcneAssocChanged, ShcnfIdList, IntPtr.Zero, IntPtr.Zero); } catch { /* ignore */ }
    }

    // ------------------------------------------------------------------ utilitaires

    private static bool FilesEqual(string a, string b)
    {
        try
        {
            var fa = new FileInfo(a);
            var fb = new FileInfo(b);
            if (!fa.Exists || !fb.Exists) return false;
            if (fa.Length != fb.Length) return false;
            using var sa = File.OpenRead(a);
            using var sb = File.OpenRead(b);
            var ba = new byte[8192];
            var bb = new byte[8192];
            int ra;
            while ((ra = sa.Read(ba, 0, ba.Length)) > 0)
            {
                var rb = sb.Read(bb, 0, ra);
                if (rb != ra) return false;
                for (var i = 0; i < ra; i++)
                {
                    if (ba[i] != bb[i]) return false;
                }
            }
            return sb.ReadByte() < 0;
        }
        catch
        {
            return false;
        }
    }

    private static T RunSta<T>(Func<T> func)
    {
        T result = default!;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { result = func(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        thread.Join();
        if (failure != null) throw failure;
        return result;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            var big = _big;
            var small = _small;
            var origBig = _origBig;
            var origSmall = _origSmall;
            _big = _small = IntPtr.Zero;
            _origBig = _origSmall = IntPtr.Zero;
            if (big != IntPtr.Zero) { try { DestroyIcon(big); } catch { /* ignore */ } }
            if (small != IntPtr.Zero && small != big) { try { DestroyIcon(small); } catch { /* ignore */ } }
            if (origBig != IntPtr.Zero) { try { DestroyIcon(origBig); } catch { /* ignore */ } }
            if (origSmall != IntPtr.Zero && origSmall != origBig) { try { DestroyIcon(origSmall); } catch { /* ignore */ } }
        }
    }

    // ------------------------------------------------------------------ win32

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam,
        uint flags, uint timeout, out IntPtr result);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr hInst, string name, uint type, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern uint ExtractIconEx(string file, int iconIndex, out IntPtr large,
        out IntPtr small, uint icons);
}
