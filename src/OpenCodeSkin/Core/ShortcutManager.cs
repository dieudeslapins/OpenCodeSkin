using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenCodeSkin.Core;

/// <summary>Crée les raccourcis Windows (paramétrage + démarrage automatique).</summary>
public static class ShortcutManager
{
    public static string ExePath
    {
        get
        {
            var path = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path)) return path;
            return Process.GetCurrentProcess().MainModule?.FileName
                   ?? Path.Combine(AppContext.BaseDirectory, "OpenCodeSkin.exe");
        }
    }

    public static string DataDir
    {
        get
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "OpenCodeSkin");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static string DesktopShortcut =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            "OpenCode Skin - Paramétrage.lnk");

    public static string StartMenuShortcut =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            "OpenCode Skin - Paramétrage.lnk");

    public static string StartupShortcut =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            "OpenCode Skin.lnk");

    public static bool IsStartupEnabled => File.Exists(StartupShortcut);

    /// <summary>Crée le raccourci « paramétrage » sur le Bureau et dans le menu Démarrer.</summary>
    public static bool InstallSettingsShortcuts(out string message)
    {
        var okDesktop = Create(DesktopShortcut, "--settings", "Ouvrir le paramétrage d'OpenCode Skin");
        var okMenu = Create(StartMenuShortcut, "--settings", "Ouvrir le paramétrage d'OpenCode Skin");
        message = okDesktop && okMenu
            ? "Raccourci créé sur le Bureau et dans le menu Démarrer (icône transparente)."
            : okDesktop
                ? "Raccourci créé sur le Bureau (icône transparente)."
                : okMenu
                    ? "Raccourci créé dans le menu Démarrer (icône transparente)."
                    : "Impossible de créer le raccourci (WScript.Shell indisponible).";
        return okDesktop || okMenu;
    }

    /// <summary>Ajoute ou retire le lancement automatique au démarrage de Windows.</summary>
    public static bool SetStartup(bool enabled, out string message)
    {
        try
        {
            if (!enabled)
            {
                if (File.Exists(StartupShortcut)) File.Delete(StartupShortcut);
                message = "Lancement automatique désactivé.";
                return true;
            }

            var ok = Create(StartupShortcut, "--background", "OpenCode Skin (injection permanente)");
            message = ok
                ? "OpenCode Skin démarrera avec Windows, en arrière-plan."
                : "Impossible de créer le raccourci de démarrage.";
            return ok;
        }
        catch (Exception ex)
        {
            message = "Raccourci de démarrage : " + ex.Message;
            return false;
        }
    }

    public static bool Create(string shortcutPath, string arguments, string description)
    {
        try
        {
            var parent = Path.GetDirectoryName(shortcutPath);
            if (!string.IsNullOrWhiteSpace(parent)) Directory.CreateDirectory(parent);

            var icon = EnsureInvisibleIcon();
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return false;

            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic link = shell.CreateShortcut(shortcutPath);
            link.TargetPath = ExePath;
            link.Arguments = arguments;
            link.WorkingDirectory = Path.GetDirectoryName(ExePath) ?? AppContext.BaseDirectory;
            link.IconLocation = icon + ",0";
            link.Description = description;
            link.WindowStyle = 1;
            link.Save();

            try { Marshal.FinalReleaseComObject(link); } catch { /* ignore */ }
            try { Marshal.FinalReleaseComObject(shell); } catch { /* ignore */ }
            return File.Exists(shortcutPath);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Génère une icône 32×32 entièrement transparente.</summary>
    public static string EnsureInvisibleIcon()
    {
        var path = Path.Combine(DataDir, "icone-invisible.ico");
        if (!File.Exists(path))
        {
            File.WriteAllBytes(path, BuildTransparentIcon());
        }
        return path;
    }

    private static byte[] BuildTransparentIcon()
    {
        const int size = 32;
        var xorSize = size * size * 4;
        var andSize = size * size / 8;
        var imageSize = 40 + xorSize + andSize;

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);

        // ICONDIR
        writer.Write((ushort)0);
        writer.Write((ushort)1);
        writer.Write((ushort)1);

        // ICONDIRENTRY
        writer.Write((byte)size);
        writer.Write((byte)size);
        writer.Write((byte)0);
        writer.Write((byte)0);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write((uint)imageSize);
        writer.Write((uint)22);

        // BITMAPINFOHEADER (hauteur doublée : XOR + masque AND)
        writer.Write((uint)40);
        writer.Write(size);
        writer.Write(size * 2);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write((uint)0);
        writer.Write((uint)xorSize);
        writer.Write(0);
        writer.Write(0);
        writer.Write((uint)0);
        writer.Write((uint)0);

        writer.Write(new byte[xorSize]);
        writer.Write(new byte[andSize]);
        writer.Flush();
        return stream.ToArray();
    }
}
