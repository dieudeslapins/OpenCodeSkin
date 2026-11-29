using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace OpenCodeSkin.Core;

/// <summary>
/// Petit serveur HTTP local (127.0.0.1) qui sert les vidéos de fond d'écran à
/// Chromium. Les vidéos ne peuvent pas passer par un data URI (trop lourdes) et
/// la page d'OpenCode (oc://) n'a pas accès aux fichiers locaux : on les expose
/// donc sur la boucle locale, avec le support des requêtes « Range » nécessaire
/// à la lecture et à la boucle d'une vidéo.
/// </summary>
public sealed class WallpaperMediaServer : IDisposable
{
    private static readonly Lazy<WallpaperMediaServer> Lazy = new(() => new WallpaperMediaServer());

    public static WallpaperMediaServer Instance => Lazy.Value;

    private readonly object _gate = new();
    private readonly Dictionary<string, string> _files = new(StringComparer.OrdinalIgnoreCase);
    private TcpListener? _listener;
    private int _port;

    /// <summary>Enregistre un fichier et renvoie son URL locale stable.</summary>
    public string Register(string path)
    {
        var full = Path.GetFullPath(path);
        var id = Hash(full);
        lock (_gate)
        {
            _files[id] = full;
            EnsureStartedLocked();
            return "http://127.0.0.1:" + _port.ToString() + "/media/" + id;
        }
    }

    private static string Hash(string value)
    {
        // FNV-1a : identifiant court et stable, suffisant pour un dictionnaire
        // local (aucune garantie cryptographique nécessaire).
        unchecked
        {
            var h = 2166136261u;
            foreach (var c in value)
            {
                h ^= c;
                h *= 16777619u;
            }
            return h.ToString("x8") + ((uint)value.Length).ToString("x8");
        }
    }

    private void EnsureStartedLocked()
    {
        if (_listener is not null) return;

        // Le port est choisi par le système ; il peut être repris entre le test
        // et le démarrage, d'où quelques essais.
        for (var attempt = 0; attempt < 3 && _listener is null; attempt++)
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();

            try
            {
                var listener = new TcpListener(IPAddress.Loopback, port);
                listener.Start();
                _port = port;
                _listener = listener;
                _ = Task.Run(AcceptLoopAsync);
            }
            catch (SocketException)
            {
                // port déjà repris : nouvel essai
            }
        }

        if (_listener is null)
            throw new IOException("Serveur vidéo local indisponible.");
    }

    private async Task AcceptLoopAsync()
    {
        while (true)
        {
            TcpClient client;
            try
            {
                var listener = _listener;
                if (listener is null) return;
                client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
            }
            catch
            {
                return;
            }

            _ = Task.Run(() => HandleAsync(client));
        }
    }

    private async Task HandleAsync(TcpClient client)
    {
        try
        {
            using (client)
            using (var stream = client.GetStream())
            {
                var head = await ReadHeadAsync(stream).ConfigureAwait(false);
                if (head is null) return;

                var lines = head.Split("\r\n", StringSplitOptions.None);
                var request = lines[0].Split(' ');
                if (request.Length < 2) return;

                var method = request[0].ToUpperInvariant();
                if (method == "OPTIONS")
                {
                    await WriteOptionsAsync(stream).ConfigureAwait(false);
                    return;
                }
                if (method is not ("GET" or "HEAD"))
                {
                    await WriteStatusAsync(stream, "405 Method Not Allowed").ConfigureAwait(false);
                    return;
                }

                var target = request[1].Split('?')[0];
                var segments = target.Trim('/').Split('/');
                if (segments.Length < 2 || segments[0] != "media")
                {
                    await WriteStatusAsync(stream, "404 Not Found").ConfigureAwait(false);
                    return;
                }

                string? path;
                lock (_gate)
                {
                    _files.TryGetValue(segments[1], out path);
                }

                if (path is null || !File.Exists(path))
                {
                    await WriteStatusAsync(stream, "404 Not Found").ConfigureAwait(false);
                    return;
                }

                var length = new FileInfo(path).Length;
                if (length <= 0)
                {
                    await WriteStatusAsync(stream, "404 Not Found").ConfigureAwait(false);
                    return;
                }

                var (start, end, partial) = ParseRange(lines, length);
                if (start >= length || start > end)
                {
                    await WriteStatusAsync(stream, "416 Range Not Satisfiable").ConfigureAwait(false);
                    return;
                }

                var header = new StringBuilder();
                header.Append(partial ? "HTTP/1.1 206 Partial Content\r\n" : "HTTP/1.1 200 OK\r\n");
                header.Append("Content-Type: ").Append(MimeFor(path)).Append("\r\n");
                header.Append("Content-Length: ").Append(end - start + 1).Append("\r\n");
                header.Append("Accept-Ranges: bytes\r\n");
                if (partial)
                {
                    header.Append("Content-Range: bytes ").Append(start).Append('-').Append(end)
                        .Append('/').Append(length).Append("\r\n");
                }
                header.Append("Cache-Control: no-cache\r\n");
                header.Append("Access-Control-Allow-Origin: *\r\n");
                header.Append("Connection: close\r\n\r\n");

                var headerBytes = Encoding.ASCII.GetBytes(header.ToString());
                await stream.WriteAsync(headerBytes).ConfigureAwait(false);
                if (method == "HEAD") return;

                using var file = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);
                file.Position = start;
                var remaining = end - start + 1;
                var buffer = new byte[64 * 1024];
                while (remaining > 0)
                {
                    var want = (int)Math.Min(buffer.Length, remaining);
                    var read = await file.ReadAsync(buffer.AsMemory(0, want)).ConfigureAwait(false);
                    if (read <= 0) break;
                    await stream.WriteAsync(buffer.AsMemory(0, read)).ConfigureAwait(false);
                    remaining -= read;
                }
            }
        }
        catch
        {
            // Client parti, fichier verrouillé… : rien à signaler.
        }
    }

    private static async Task<string?> ReadHeadAsync(NetworkStream stream)
    {
        var buffer = new byte[8192];
        var sb = new StringBuilder();
        while (sb.Length < 32 * 1024)
        {
            var read = await stream.ReadAsync(buffer.AsMemory()).ConfigureAwait(false);
            if (read <= 0) return null;
            sb.Append(Encoding.ASCII.GetString(buffer, 0, read));
            if (sb.ToString().Contains("\r\n\r\n", StringComparison.Ordinal)) break;
        }
        return sb.ToString();
    }

    private static (long Start, long End, bool Partial) ParseRange(string[] lines, long length)
    {
        foreach (var line in lines)
        {
            var index = line.IndexOf(':');
            if (index <= 0) continue;
            if (!line[..index].Trim().Equals("Range", StringComparison.OrdinalIgnoreCase)) continue;

            var value = line[(index + 1)..].Trim();
            if (!value.StartsWith("bytes=", StringComparison.OrdinalIgnoreCase)) break;
            var spec = value[6..].Split(',')[0].Trim();
            var dash = spec.IndexOf('-');
            if (dash < 0) break;

            var startText = spec[..dash].Trim();
            var endText = spec[(dash + 1)..].Trim();

            long start = 0;
            long end = length - 1;
            if (startText.Length == 0)
            {
                // Suffixe : « bytes=-500 » = les 500 derniers octets.
                if (!long.TryParse(endText, out var suffix) || suffix <= 0) break;
                start = Math.Max(0, length - suffix);
            }
            else
            {
                if (!long.TryParse(startText, out start)) break;
                if (endText.Length > 0 && long.TryParse(endText, out var parsedEnd)) end = parsedEnd;
            }

            if (start < 0) start = 0;
            if (end >= length) end = length - 1;
            if (start > end) return (length, length - 1, true);
            return (start, end, true);
        }

        return (0, length - 1, false);
    }

    private static Task WriteStatusAsync(NetworkStream stream, string status)
    {
        var bytes = Encoding.ASCII.GetBytes(
            "HTTP/1.1 " + status + "\r\nContent-Length: 0\r\nAccess-Control-Allow-Origin: *\r\n" +
            "Connection: close\r\n\r\n");
        return stream.WriteAsync(bytes).AsTask();
    }

    private static Task WriteOptionsAsync(NetworkStream stream)
    {
        var bytes = Encoding.ASCII.GetBytes(
            "HTTP/1.1 204 No Content\r\nContent-Length: 0\r\n" +
            "Access-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, HEAD, OPTIONS\r\n" +
            "Access-Control-Allow-Headers: Range\r\n" +
            "Access-Control-Expose-Headers: Content-Range, Content-Length, Accept-Ranges\r\n" +
            "Connection: close\r\n\r\n");
        return stream.WriteAsync(bytes).AsTask();
    }

    private static string MimeFor(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".webm" => "video/webm",
        ".ogv" => "video/ogg",
        ".mov" => "video/quicktime",
        ".m4v" => "video/mp4",
        _ => "video/mp4",
    };

    public void Dispose()
    {
        lock (_gate)
        {
            try { _listener?.Stop(); } catch { }
            _listener = null;
            _files.Clear();
        }
    }
}
