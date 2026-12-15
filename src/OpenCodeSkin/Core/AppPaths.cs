using System.IO;

namespace OpenCodeSkin.Core;

/// <summary>
/// Emplacements des données de l'application. En mode portable (fichier
/// marqueur « portable » ou « OpenCodeSkin.portable » à côté de l'exécutable),
/// la configuration et les GIF sont stockés dans « data » à côté de l'exe.
/// </summary>
public static class AppPaths
{
    public static bool IsPortable { get; } = DetectPortable();

    public static string DataDir { get; } = ResolveDataDir();

    public static string ConfigPath => Path.Combine(DataDir, "skin.json");

    public static string ChanDir => Path.Combine(DataDir, "chan");

    private static bool DetectPortable()
    {
        try
        {
            var dir = AppContext.BaseDirectory;
            return File.Exists(Path.Combine(dir, "portable")) ||
                   File.Exists(Path.Combine(dir, "OpenCodeSkin.portable"));
        }
        catch
        {
            return false;
        }
    }

    private static string ResolveDataDir()
    {
        string dir;
        if (IsPortable)
        {
            dir = Path.Combine(AppContext.BaseDirectory, "data");
        }
        else
        {
            dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "OpenCodeSkin");
        }

        try { Directory.CreateDirectory(dir); } catch { /* sans conséquence */ }
        return dir;
    }
}
