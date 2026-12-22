using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace OpenCodeSkin.Core;

/// <summary>Everything we know about the installed OpenCode Desktop app.</summary>
public sealed class OpenCodeApp
{
    private const string OriginalGate = "return!e.packaged||e.channel===`beta`}";
    private const string PatchedGate = "return!0         ||e.channel===`beta`}";

    // Neutralisation de l'updater (electron-updater) dans out/main/platform-*.js.
    // Les remplacements conservent exactement la longueur d'origine : les offsets
    // de l'archive asar restent valides.
    private const string UpdateCheckOriginal = "x.checkForUpdates()";
    private const string UpdateCheckBlocked = "Promise.resolve(!1)";
    private const string UpdateInstallOriginal = "x.quitAndInstall()";
    private const string UpdateInstallBlocked = "throw Error(`maj`)";
    private const string FallbackUpdaterCacheDir = "@opencodedesktop-updater";

    /// <summary>
    /// Variable lue par OpenCode Desktop au démarrage pour ouvrir le canal CDP.
    /// Une fois app.asar patché, elle rend chaque lancement « normal » injectable,
    /// sans devoir passer par les paramètres ni relancer l'application.
    /// </summary>
    public const string DebugPortEnvironmentVariable = "OPENCODE_DESKTOP_REMOTE_DEBUGGING_PORT";

    private const int WmSettingChange = 0x001A;
    private const uint SmtoAbortIfHung = 0x0002;
    private static readonly IntPtr HwndBroadcast = new(0xFFFF);

    private Dictionary<string, AsarEntry>? _index;
    private long _indexStamp;
    private UpdateBlockState _updateState = UpdateBlockState.Unknown;
    private long _updateStateStamp;

    public string ExePath { get; init; } = "";
    public string AppDir { get; init; } = "";
    public string AsarPath { get; init; } = "";
    public string BackupPath { get; init; } = "";

    /// <summary>Racine du paquet portable (dossier contenant app\ et profile\), sinon AppDir.</summary>
    public string RootDir { get; init; } = "";

    /// <summary>Profil isolé de la version portable (dossier profile\), sinon vide.</summary>
    public string UserDataRoot { get; init; } = "";

    /// <summary>Vrai pour un paquet portable (app\OpenCode.exe + profile\).</summary>
    public bool IsPortable { get; init; }

    /// <summary>Dossier où chercher DevToolsActivePort (profil portable), sinon null.</summary>
    public string? DebugPortRoot => IsPortable && UserDataRoot.Length > 0 ? UserDataRoot : null;

    public static OpenCodeApp? Detect(string? customPath = null)
    {
        // 1. Dossier choisi par l'utilisateur.
        if (!string.IsNullOrWhiteSpace(customPath))
        {
            var custom = FromPath(customPath);
            if (custom != null) return custom;
        }

        // 2. Dossier portable indiqué par le lanceur (OPENCODE_DESKTOP_TEST_ROOT).
        var testRoot = Environment.GetEnvironmentVariable("OPENCODE_DESKTOP_TEST_ROOT");
        if (!string.IsNullOrWhiteSpace(testRoot))
        {
            var root = Path.GetDirectoryName(
                testRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (root != null)
            {
                var portable = FromPath(root);
                if (portable != null) return portable;
            }
        }

        // 3. Installation classique.
        var candidates = new List<string>();
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        candidates.Add(Path.Combine(local, "Programs", "ai.opencode.desktop", "OpenCode.exe"));
        candidates.Add(Path.Combine(local, "Programs", "ai.opencode.desktop.beta", "OpenCode.exe"));
        candidates.Add(Path.Combine(local, "Programs", "ai.opencode.desktop.dev", "OpenCode.exe"));

        var programs = Path.Combine(local, "Programs");
        if (Directory.Exists(programs))
        {
            foreach (var dir in Directory.GetDirectories(programs))
            {
                if (Path.GetFileName(dir).Contains("opencode", StringComparison.OrdinalIgnoreCase))
                {
                    candidates.Add(Path.Combine(dir, "OpenCode.exe"));
                }
            }
        }

        foreach (var exe in candidates.Distinct())
        {
            var app = FromPath(exe);
            if (app != null) return app;
        }

        // 4. Version portable : à côté de l'injecteur, puis dans Documents.
        var baseDir = AppContext.BaseDirectory.TrimEnd(
            Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var portableCandidates = new List<string>
        {
            Path.Combine(baseDir, "OpenCode-Portable"),
            Path.Combine(baseDir, "OpenCode Portable"),
            Path.Combine(baseDir, "OpenCode 2.2.7 Portable"),
        };

        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (!string.IsNullOrWhiteSpace(documents))
        {
            portableCandidates.Add(Path.Combine(documents, "OpenCode-Portable"));
        }

        foreach (var path in portableCandidates.Distinct())
        {
            var app = FromPath(path);
            if (app != null) return app;
        }

        return null;
    }

    /// <summary>
    /// Reconnaît un exécutable, un dossier d'installation ou la racine d'un
    /// paquet portable (celle qui contient app\OpenCode.exe et profile\).
    /// </summary>
    public static OpenCodeApp? FromPath(string path)
    {
        try
        {
            path = (path ?? "").Trim().Trim('"');
            if (path.Length == 0) return null;

            if (File.Exists(path))
            {
                var name = Path.GetFileName(path);
                if (name.Equals("OpenCode.exe", StringComparison.OrdinalIgnoreCase))
                {
                    return FromExe(path, null, null);
                }
                // Lanceur portable (OpenCode 2.2.7 Portable.exe) ou raccourci :
                // on prend le dossier qui le contient.
                var dir = Path.GetDirectoryName(path);
                return dir == null ? null : FromPath(dir);
            }

            if (!Directory.Exists(path)) return null;

            var direct = FromRoot(path);
            if (direct != null) return direct;

            var asAppDir = FromExe(Path.Combine(path, "OpenCode.exe"), null, null);
            if (asAppDir != null) return asAppDir;

            // L'utilisateur a pu choisir le dossier parent (OpenCode-Portable).
            foreach (var sub in Directory.EnumerateDirectories(path))
            {
                var nested = FromRoot(sub);
                if (nested != null) return nested;
            }
        }
        catch
        {
            // chemin illisible ou dossier protégé
        }
        return null;
    }

    private static OpenCodeApp? FromRoot(string root)
    {
        var exe = Path.Combine(root, "app", "OpenCode.exe");
        if (!File.Exists(exe)) return null;
        return FromExe(exe, root, Path.Combine(root, "profile"));
    }

    private static OpenCodeApp? FromExe(string exe, string? rootDir, string? userDataRoot)
    {
        var dir = Path.GetDirectoryName(exe);
        if (dir == null) return null;
        var asar = Path.Combine(dir, "resources", "app.asar");
        if (!File.Exists(asar)) return null;

        var portable = userDataRoot != null;
        if (rootDir == null && Path.GetFileName(dir).Equals("app", StringComparison.OrdinalIgnoreCase))
        {
            // app\OpenCode.exe sans indication explicite : paquet portable si
            // le dossier parent ressemble à un paquet portable.
            var parent = Path.GetDirectoryName(dir);
            if (parent != null)
            {
                var profile = Path.Combine(parent, "profile");
                if (Directory.Exists(profile) ||
                    File.Exists(Path.Combine(parent, "Lancer OpenCode Portable.cmd")) ||
                    Directory.EnumerateFiles(parent, "*Portable*.exe").Any())
                {
                    rootDir = parent;
                    userDataRoot = profile;
                    portable = true;
                }
            }
        }

        return new OpenCodeApp
        {
            ExePath = exe,
            AppDir = dir,
            AsarPath = asar,
            BackupPath = asar + ".ocx-backup",
            RootDir = rootDir ?? dir,
            UserDataRoot = userDataRoot ?? "",
            IsPortable = portable,
        };
    }

    public static bool IsRunning(string? exePath = null)
    {
        foreach (var process in Process.GetProcessesByName("OpenCode"))
        {
            if (exePath == null || MatchesExe(process, exePath)) return true;
        }
        return false;
    }

    private static bool MatchesExe(Process process, string exePath)
    {
        try
        {
            return string.Equals(process.MainModule?.FileName, exePath,
                StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Active/désactive le canal de debug pour les lancements normaux d'OpenCode.
    /// Écrit la variable au niveau utilisateur et prévient Explorer pour que les
    /// raccourcis (menu Démarrer, Bureau, barre des tâches) en héritent aussitôt.
    /// </summary>
    public static void SetDebugEnvironment(int port, bool enabled)
    {
        try
        {
            var value = enabled ? port.ToString(CultureInfo.InvariantCulture) : null;
            var current = Environment.GetEnvironmentVariable(
                DebugPortEnvironmentVariable, EnvironmentVariableTarget.User);
            if (string.Equals(current, value, StringComparison.Ordinal)) return;

            Environment.SetEnvironmentVariable(
                DebugPortEnvironmentVariable, value, EnvironmentVariableTarget.User);
            BroadcastEnvironmentChange();
        }
        catch
        {
            // Variables d'environnement verrouillées : le lancement direct par
            // l'injecteur (argument --remote-debugging-port) reste disponible.
        }
    }

    private static void BroadcastEnvironmentChange()
    {
        try
        {
            SendMessageTimeout(HwndBroadcast, WmSettingChange, IntPtr.Zero, "Environment",
                SmtoAbortIfHung, 2000, out _);
        }
        catch
        {
            // sans conséquence : les nouveaux processus enfants liront la variable
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam,
        string lParam, uint flags, uint timeout, out IntPtr result);

    public static void CloseRunning(int waitMs = 7000, string? exePath = null)
    {
        foreach (var p in Process.GetProcessesByName("OpenCode"))
        {
            if (exePath != null && !MatchesExe(p, exePath)) continue;
            try { p.CloseMainWindow(); } catch { /* ignore */ }
        }
        var until = Environment.TickCount64 + waitMs;
        while (Environment.TickCount64 < until && IsRunning(exePath)) Thread.Sleep(150);
        foreach (var p in Process.GetProcessesByName("OpenCode"))
        {
            if (exePath != null && !MatchesExe(p, exePath)) continue;
            try { p.Kill(true); } catch { /* ignore */ }
        }
        Thread.Sleep(500);
    }

    // ------------------------------------------------------------- asar access

    private sealed record AsarEntry(long Offset, int Size);

    /// <summary>
    /// Lit l'index de l'archive asar (chemin -> position/taille) et le garde en
    /// cache tant que le fichier n'a pas changé.
    /// </summary>
    private Dictionary<string, AsarEntry>? GetIndex()
    {
        try
        {
            var stamp = Stamp();
            if (_index != null && stamp == _indexStamp) return _index;

            using var fs = new FileStream(AsarPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var head = new byte[16];
            fs.ReadExactly(head, 0, 16);
            var payloadSize = BitConverter.ToUInt32(head, 4);
            var jsonSize = BitConverter.ToUInt32(head, 12);
            var buffer = new byte[jsonSize];
            fs.Seek(16, SeekOrigin.Begin);
            fs.ReadExactly(buffer, 0, buffer.Length);

            using var doc = JsonDocument.Parse(buffer);
            if (!doc.RootElement.TryGetProperty("files", out var root)) return null;

            var index = new Dictionary<string, AsarEntry>(StringComparer.Ordinal);
            WalkFiles(root, "", 8L + payloadSize, index);
            _index = index;
            _indexStamp = stamp;
            return index;
        }
        catch
        {
            return null;
        }
    }

    private long Stamp()
    {
        try
        {
            var info = new FileInfo(AsarPath);
            return info.Length ^ info.LastWriteTimeUtc.Ticks;
        }
        catch
        {
            return 0;
        }
    }

    private void InvalidateIndex()
    {
        _index = null;
        _indexStamp = 0;
        _updateState = UpdateBlockState.Unknown;
        _updateStateStamp = 0;
    }

    private static void WalkFiles(JsonElement node, string prefix, long baseOffset,
        Dictionary<string, AsarEntry> index)
    {
        foreach (var prop in node.EnumerateObject())
        {
            var path = prefix.Length == 0 ? prop.Name : prefix + "/" + prop.Name;
            var value = prop.Value;
            if (value.TryGetProperty("files", out var children))
            {
                WalkFiles(children, path, baseOffset, index);
                continue;
            }
            if (!value.TryGetProperty("size", out _)) continue;
            var size = ReadLong(value, "size");
            if (size <= 0 || size > int.MaxValue / 2) continue;
            index[path] = new AsarEntry(baseOffset + ReadLong(value, "offset"), (int)size);
        }
    }

    private static long ReadLong(JsonElement node, string name)
    {
        if (!node.TryGetProperty(name, out var el)) return 0;
        return el.ValueKind switch
        {
            JsonValueKind.Number => el.GetInt64(),
            JsonValueKind.String => long.TryParse(el.GetString(), out var v) ? v : 0,
            _ => 0,
        };
    }

    private static byte[] ReadEntry(FileStream fs, AsarEntry entry)
    {
        var buffer = new byte[entry.Size];
        fs.Seek(entry.Offset, SeekOrigin.Begin);
        fs.ReadExactly(buffer, 0, buffer.Length);
        return buffer;
    }

    /// <summary>Recherche d'un motif ASCII dans un tableau d'octets (offsets asar fiables).</summary>
    private static int IndexOfBytes(byte[] haystack, string needle, int start = 0)
    {
        var pattern = Encoding.UTF8.GetBytes(needle);
        var last = haystack.Length - pattern.Length;
        for (var i = Math.Max(0, start); i <= last; i++)
        {
            if (haystack[i] != pattern[0]) continue;
            var match = true;
            for (var j = 1; j < pattern.Length; j++)
            {
                if (haystack[i + j] == pattern[j]) continue;
                match = false;
                break;
            }
            if (match) return i;
        }
        return -1;
    }

    private string? ReadEntryText(string path)
    {
        var index = GetIndex();
        if (index == null || !index.TryGetValue(path, out var entry)) return null;
        try
        {
            using var fs = new FileStream(AsarPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return Encoding.UTF8.GetString(ReadEntry(fs, entry));
        }
        catch
        {
            return null;
        }
    }

    private string? ReadMainBundleText() => ReadEntryText("out/main/index.js");

    public PatchState GetPatchState()
    {
        if (!File.Exists(AsarPath)) return PatchState.Missing;
        var text = ReadMainBundleText();
        if (text == null) return PatchState.Unsupported;
        if (text.Contains(OriginalGate, StringComparison.Ordinal)) return PatchState.Untouched;
        if (text.Contains(PatchedGate, StringComparison.Ordinal)) return PatchState.Patched;
        return PatchState.Unsupported;
    }

    /// <summary>
    /// État du blocage des mises à jour dans app.asar.
    /// </summary>
    public UpdateBlockState GetUpdateBlockState()
    {
        var stamp = Stamp();
        if (_updateStateStamp == stamp && _updateState != UpdateBlockState.Unknown)
            return _updateState;

        UpdateBlockState state;
        if (!File.Exists(AsarPath) || GetIndex() == null)
        {
            state = UpdateBlockState.Unknown;
        }
        else
        {
            var chunk = FindUpdaterChunk();
            if (chunk == null)
            {
                state = UpdateBlockState.NotApplicable;
            }
            else
            {
                var text = chunk.Value.Text;
                var checkBlocked = text.Contains(UpdateCheckBlocked, StringComparison.Ordinal);
                var installBlocked = text.Contains(UpdateInstallBlocked, StringComparison.Ordinal);
                var checkOpen = text.Contains(UpdateCheckOriginal, StringComparison.Ordinal);
                var installOpen = text.Contains(UpdateInstallOriginal, StringComparison.Ordinal);
                state = checkBlocked && installBlocked && !checkOpen && !installOpen
                    ? UpdateBlockState.Blocked
                    : checkOpen || installOpen
                        ? UpdateBlockState.Unblocked
                        : UpdateBlockState.Unsupported;
            }
        }

        _updateState = state;
        _updateStateStamp = stamp;
        return state;
    }

    /// <summary>Retrouve le chunk d'updater (electron-updater) dans out/main.</summary>
    private (string Path, AsarEntry Entry, string Text)? FindUpdaterChunk()
    {
        var index = GetIndex();
        if (index == null) return null;

        var files = index
            .Where(kv => kv.Key.StartsWith("out/main/", StringComparison.Ordinal) &&
                         kv.Key.EndsWith(".js", StringComparison.Ordinal) &&
                         kv.Value.Size < (4 << 20))
            .OrderBy(kv => kv.Key.StartsWith("out/main/platform-", StringComparison.Ordinal) ? 0 : 1)
            .ToList();

        try
        {
            using var fs = new FileStream(AsarPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            foreach (var kv in files)
            {
                var bytes = ReadEntry(fs, kv.Value);
                var text = Encoding.UTF8.GetString(bytes);
                // Marqueurs stables, présents que l'updater soit intact ou déjà
                // neutralisé (les appels patchés disparaissent du code).
                if (!text.Contains("electron-updater", StringComparison.Ordinal)) continue;
                if (!text.Contains("before-quit-for-update", StringComparison.Ordinal)) continue;
                return (kv.Key, kv.Value, text);
            }
        }
        catch
        {
            // archive en cours d'écriture : nouvel essai plus tard
        }
        return null;
    }

    /// <summary>
    /// Neutralise durablement l'updater d'OpenCode : la vérification renvoie
    /// toujours « à jour » (donc aucune proposition de mise à jour) et
    /// l'installation refuse de s'exécuter. Supprime aussi l'installateur déjà
    /// téléchargé dans le cache d'electron-updater.
    /// </summary>
    public async Task<bool> EnsureUpdateBlockAsync(Action<string> log, CancellationToken ct)
    {
        var state = await Task.Run(GetUpdateBlockState, ct);
        if (state is UpdateBlockState.Blocked or UpdateBlockState.NotApplicable)
        {
            // Suppression d'un installateur de plusieurs centaines de Mo :
            // jamais sur le thread d'interface.
            await Task.Run(() => RemoveUpdaterCache(log), ct);
            return state == UpdateBlockState.Blocked;
        }
        if (state == UpdateBlockState.Unsupported)
        {
            log("Version d'OpenCode non reconnue : blocage des mises à jour impossible.");
            return false;
        }

        var chunk = await Task.Run(FindUpdaterChunk, ct);
        if (chunk == null)
        {
            log("Bloc d'updater introuvable dans app.asar.");
            return false;
        }

        log("Blocage des mises à jour d'OpenCode…");
        try
        {
            await Task.Run(() =>
            {
                using var fs = new FileStream(AsarPath, FileMode.Open, FileAccess.ReadWrite,
                    FileShare.ReadWrite);
                PatchEntry(fs, chunk.Value.Entry, UpdateCheckOriginal, UpdateCheckBlocked);
                PatchEntry(fs, chunk.Value.Entry, UpdateInstallOriginal, UpdateInstallBlocked);
                fs.Flush(true);
            }, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            InvalidateIndex();
            log("Blocage des mises à jour reporté : " + ex.Message);
            return false;
        }

        InvalidateIndex();
        await Task.Run(() => RemoveUpdaterCache(log), ct);
        log("Mises à jour d'OpenCode bloquées.");
        return GetUpdateBlockState() == UpdateBlockState.Blocked;
    }

    private static void PatchEntry(FileStream fs, AsarEntry entry, string original, string replacement)
    {
        var bytes = ReadEntry(fs, entry);
        var idx = IndexOfBytes(bytes, original);
        if (idx < 0)
        {
            if (IndexOfBytes(bytes, replacement) >= 0) return;
            throw new InvalidOperationException($"Motif introuvable : {original}");
        }

        var source = Encoding.UTF8.GetBytes(original);
        var data = Encoding.UTF8.GetBytes(replacement);
        if (source.Length != data.Length)
            throw new InvalidOperationException("Remplacement de longueur différente.");

        fs.Seek(entry.Offset + idx, SeekOrigin.Begin);
        fs.Write(data, 0, data.Length);
        fs.Flush(true);
    }

    /// <summary>Supprime l'installateur en cache d'electron-updater (silencieux).</summary>
    public void CleanUpdaterCache() => RemoveUpdaterCache(_ => { });

    /// <summary>Supprime l'installateur et l'état « prêt » conservés par electron-updater.</summary>
    private void RemoveUpdaterCache(Action<string> log)
    {
        RemoveStagedUpdates(log);
        try
        {
            var name = ReadUpdaterCacheDirName() ?? FallbackUpdaterCacheDir;
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name);
            if (!Directory.Exists(dir)) return;
            Directory.Delete(dir, recursive: true);
            log("Installateur de mise à jour supprimé.");
        }
        catch
        {
            // Fichier encore verrouillé : nouvelle tentative au prochain passage.
        }
    }

    /// <summary>
    /// Supprime les installations déjà extraites par l'installateur NSIS
    /// (dossier « Programs\ai.opencode.desktop.update-* ») : sans cela, une
    /// mise à jour téléchargée avant le blocage reste prête à être appliquée.
    /// </summary>
    private void RemoveStagedUpdates(Action<string> log)
    {
        try
        {
            var programs = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs");
            if (!Directory.Exists(programs)) return;
            foreach (var dir in Directory.EnumerateDirectories(programs, "ai.opencode.desktop.update-*"))
            {
                try
                {
                    Directory.Delete(dir, recursive: true);
                    log("Mise à jour en attente supprimée.");
                }
                catch
                {
                    // Dossier verrouillé : nouvelle tentative au prochain passage.
                }
            }
        }
        catch
        {
            // sans conséquence
        }
    }

    private string? ReadUpdaterCacheDirName()
    {
        try
        {
            var yml = Path.Combine(AppDir, "resources", "app-update.yml");
            if (!File.Exists(yml)) return null;
            foreach (var line in File.ReadAllLines(yml))
            {
                var trimmed = line.Trim();
                if (!trimmed.StartsWith("updaterCacheDirName:", StringComparison.OrdinalIgnoreCase))
                    continue;
                var value = trimmed["updaterCacheDirName:".Length..].Trim().Trim('\'', '"');
                return value.Length == 0 ? null : value;
            }
        }
        catch
        {
            // sans conséquence : nom de repli utilisé
        }
        return null;
    }

    /// <summary>Enables Chromium remote debugging in the packaged app (reversible).</summary>
    public async Task<bool> EnableInjectionAsync(Action<string> log, CancellationToken ct,
        bool closeIfRunning = true)
    {
        if (IsRunning(ExePath))
        {
            if (closeIfRunning)
            {
                log("Fermeture d'OpenCode…");
                await Task.Run(() => CloseRunning(7000, ExePath), ct);
            }
            else
            {
                log("OpenCode est ouvert : le patch sera pris en compte à son prochain démarrage.");
            }
        }

        var state = GetPatchState();
        if (state == PatchState.Unsupported)
        {
            log("Cette version d'OpenCode n'est pas reconnue (motif introuvable).");
            return false;
        }

        var index = GetIndex();
        if (index == null || !index.TryGetValue("out/main/index.js", out var entry))
        {
            log("Lecture de app.asar impossible.");
            return false;
        }

        if (state != PatchState.Patched)
        {
            if (!File.Exists(BackupPath))
            {
                log("Sauvegarde de app.asar (environ 250 Mo)…");
                await Task.Run(() => File.Copy(AsarPath, BackupPath, overwrite: true), ct);
            }

            log("Application du patch…");
            await Task.Run(() =>
            {
                using var fs = new FileStream(AsarPath, FileMode.Open, FileAccess.ReadWrite,
                    FileShare.ReadWrite);
                var bytes = ReadEntry(fs, entry);
                var idx = IndexOfBytes(bytes, OriginalGate);
                if (idx < 0)
                {
                    if (IndexOfBytes(bytes, PatchedGate) >= 0) return;
                    throw new InvalidOperationException("Motif introuvable dans app.asar.");
                }

                var data = Encoding.UTF8.GetBytes(PatchedGate);
                fs.Seek(entry.Offset + idx, SeekOrigin.Begin);
                fs.Write(data, 0, data.Length);
                fs.Flush(true);
            }, ct);

            InvalidateIndex();
            log("Mode injection activé.");
        }
        else
        {
            log("Le mode d'injection est déjà actif.");
        }

        // Indépendant du mode injection : l'updater doit rester neutralisé.
        await EnsureUpdateBlockAsync(log, ct);
        return true;
    }

    public async Task<bool> DisableInjectionAsync(Action<string> log, CancellationToken ct)
    {
        if (!File.Exists(BackupPath))
        {
            log("Aucune sauvegarde à restaurer.");
            return false;
        }
        if (IsRunning(ExePath)) await Task.Run(() => CloseRunning(7000, ExePath), ct);
        log("Restauration de app.asar d'origine…");
        await Task.Run(() => File.Copy(BackupPath, AsarPath, overwrite: true), ct);
        InvalidateIndex();
        log("OpenCode est revenu à son état d'origine (mises à jour de nouveau autorisées).");
        return true;
    }

    // ------------------------------------------------------------- launch + CDP

    public Process? Launch(int port, out string error)
    {
        error = "";
        if (!File.Exists(ExePath))
        {
            error = "OpenCode.exe introuvable.";
            return null;
        }
        try
        {
            if (!WaitForPortFree(port))
            {
                error = $"Le port {port} est déjà utilisé ; impossible d'ouvrir le canal d'injection.";
                return null;
            }

            var psi = new ProcessStartInfo(ExePath, $"--remote-debugging-port={port}")
            {
                WorkingDirectory = AppDir,
                UseShellExecute = false,
            };
            psi.Environment[DebugPortEnvironmentVariable] = port.ToString(CultureInfo.InvariantCulture);
            if (IsPortable && UserDataRoot.Length > 0)
            {
                Directory.CreateDirectory(UserDataRoot);
                psi.Environment["OPENCODE_DESKTOP_TEST_ROOT"] = UserDataRoot;
            }
            return Process.Start(psi);
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    public static int FreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    /// <summary>
    /// Choisit le port du canal CDP. Priorité au port réellement utilisé par
    /// l'instance OpenCode en cours, puis au port déjà publié s'il est libre,
    /// sinon au premier port libre (les ports « fantômes » sont ignorés).
    /// </summary>
    public static int ResolveDebugPort(int preferred, string? userDataRoot = null, int attempts = 40)
    {
        var active = ReadActiveDebugPort(userDataRoot);
        if (active > 0 && IsDebugPortAlive(active)) return active;

        var saved = SavedDebugPort();
        if (saved > 0 && IsPortFree(saved)) return saved;

        return FindFreePort(preferred, attempts);
    }

    /// <summary>Port actuellement publié pour les lancements normaux d'OpenCode.</summary>
    public static int SavedDebugPort()
    {
        var saved = Environment.GetEnvironmentVariable(
            DebugPortEnvironmentVariable, EnvironmentVariableTarget.User);
        return int.TryParse(saved, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) &&
               port is > 0 and <= 65535
            ? port
            : 0;
    }

    /// <summary>Premier port libre à partir du port préféré.</summary>
    public static int FindFreePort(int preferred, int attempts = 40)
    {
        for (var port = preferred; port < preferred + attempts && port <= 65535; port++)
        {
            if (IsPortFree(port)) return port;
        }
        return FreePort();
    }

    public static bool IsPortFree(int port)
    {
        try
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Vrai si un serveur CDP répond déjà sur ce port.</summary>
    public static bool IsDebugPortAlive(int port, int timeoutMs = 300)
    {
        var client = new TcpClient();
        try
        {
            using var cts = new CancellationTokenSource(timeoutMs);
            client.ConnectAsync(IPAddress.Loopback, port, cts.Token)
                .GetAwaiter().GetResult();
            return client.Connected;
        }
        catch
        {
            return false;
        }
        finally
        {
            client.Dispose();
        }
    }

    /// <summary>
    /// Port CDP réellement ouvert par l'instance OpenCode en cours, lu dans le
    /// fichier Chromium DevToolsActivePort (source de vérité).
    /// </summary>
    public static int ReadActiveDebugPort(string? userDataRoot = null)
    {
        // Version portable : le profil est isolé sous <racine>\profile et le
        // port est publié dans profile\session\DevToolsActivePort.
        if (!string.IsNullOrWhiteSpace(userDataRoot))
        {
            foreach (var relative in new[]
                     {
                         Path.Combine("session", "DevToolsActivePort"),
                         Path.Combine("desktop", "DevToolsActivePort"),
                         "DevToolsActivePort",
                     })
            {
                var port = ReadPortFile(Path.Combine(userDataRoot, relative));
                if (port > 0) return port;
            }
        }

        var file = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ai.opencode.desktop", "DevToolsActivePort");
        return ReadPortFile(file);
    }

    private static int ReadPortFile(string file)
    {
        try
        {
            if (!File.Exists(file)) return 0;
            var first = File.ReadLines(file).FirstOrDefault();
            return int.TryParse(first, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) &&
                   port is > 0 and <= 65535
                ? port
                : 0;
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>Attend que le port se libère après la fermeture d'OpenCode.</summary>
    public static bool WaitForPortFree(int port, int timeoutMs = 4000)
    {
        var until = Environment.TickCount64 + timeoutMs;
        while (Environment.TickCount64 < until)
        {
            if (IsPortFree(port)) return true;
            Thread.Sleep(200);
        }
        return IsPortFree(port);
    }

    public sealed record Target(string Url, string WebSocketUrl, string Type);

    public async Task<List<Target>> ListTargetsAsync(int port, CancellationToken ct)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var json = await http.GetStringAsync($"http://127.0.0.1:{port}/json/list", ct);
        using var doc = JsonDocument.Parse(json);
        var list = new List<Target>();
        foreach (var el in doc.RootElement.EnumerateArray())
        {
            var type = el.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
            var url = el.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
            var ws = el.TryGetProperty("webSocketDebuggerUrl", out var w) ? w.GetString() ?? "" : "";
            if (ws.Length > 0) list.Add(new Target(url, ws, type));
        }
        return list;
    }

    public async Task<CdpClient?> AttachAsync(int port, Action<string> log, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow.AddSeconds(70);
        string? lastError = null;
        while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
        {
            try
            {
                var targets = await ListTargetsAsync(port, ct);
                var pages = targets
                    .Where(t => t.Type == "page" &&
                                !t.Url.StartsWith("devtools://", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                // La dernière cible est la fenêtre la plus récente : après une
                // fermeture dans la zone de notification, c'est celle-là qu'il faut.
                var page = pages.LastOrDefault(t => t.Url.Contains("index.html", StringComparison.OrdinalIgnoreCase))
                           ?? pages.LastOrDefault();
                if (page != null)
                {
                    var client = await CdpClient.ConnectAsync(page.WebSocketUrl, ct);
                    await client.SendAsync("Runtime.enable", null, ct);
                    log("Connecté à OpenCode.");
                    return client;
                }
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
            }
            try
            {
                await Task.Delay(400, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
        if (lastError != null) log("Connexion impossible : " + lastError);
        return null;
    }

    public static string BuildInjectionScript(string css, Rgb background, string? wallpaperCss = null,
        bool keepWallpaper = false, bool wallpaperActive = false)
    {
        var cssJson = JsonSerializer.Serialize(css);
        var wallJson = wallpaperCss is null ? "null" : JsonSerializer.Serialize(wallpaperCss);
        var bgJson = JsonSerializer.Serialize(background.Hex);
        // keepWallpaper : ne touche pas au style des couches. Indispensable
        // pendant une transition — sinon un push de config (curseur, heartbeat)
        // réécrit le CSS et coupe l'animation au bout de quelques millisecondes.
        var wallUpdate = keepWallpaper
            ? ""
            : "const wid='ocx-wall-style';" +
              "const wall=" + wallJson + ";" +
              "let w=document.getElementById(wid);" +
              "if(wall===null){if(w)w.remove();}" +
              "else{" +
              "if(!w){w=document.createElement('style');w.id=wid;head.appendChild(w);}" +
              "if(w.textContent!==wall)w.textContent=wall;" +
              "}";
        return "(() => {" +
               "const head=document.head||document.documentElement;" +
               "const id='ocx-style';" +
               "let s=document.getElementById(id);" +
               "if(!s){s=document.createElement('style');s.id=id;head.appendChild(s);}" +
               "s.textContent=" + cssJson + ";" +
               wallUpdate +
               "document.documentElement.dataset.ocx='1';" +
               "document.documentElement.dataset.ocxWallpaper=" + (wallpaperActive ? "'1'" : "'0'") + ";" +
               "document.documentElement.style.backgroundColor=" + bgJson + ";" +
               "document.documentElement.style.backgroundImage='none';" +
               "return 'ok:'+s.textContent.length;})()";
    }

    public Task<string?> ApplyAsync(CdpClient client, string css, Rgb background, string? wallpaperCss,
        CancellationToken ct, bool keepWallpaper = false, bool wallpaperActive = false)
        => client.EvaluateAsync(
            BuildInjectionScript(css, background, wallpaperCss, keepWallpaper, wallpaperActive), ct);
}

public enum PatchState
{
    Missing,
    Unsupported,
    Untouched,
    Patched,
}

public enum UpdateBlockState
{
    Unknown,
    NotApplicable,
    Unsupported,
    Unblocked,
    Blocked,
}

