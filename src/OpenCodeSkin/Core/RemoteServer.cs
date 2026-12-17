using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace OpenCodeSkin.Core;

public sealed class RemoteHttpRequest
{
    public string Method { get; init; } = "GET";
    public string Path { get; init; } = "/";
    public Dictionary<string, string> Query { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Headers { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public string Body { get; init; } = "";
    public byte[]? BodyBytes { get; init; }
}

public sealed class RemoteHttpResponse
{
    public int Status { get; init; } = 200;
    public string ContentType { get; init; } = "application/json; charset=utf-8";
    public string Body { get; init; } = "";
    public byte[]? BodyBytes { get; init; }
    public Dictionary<string, string> Headers { get; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Petit serveur HTTP limité au réseau local : un TcpListener maison (pas
/// besoin de droits administrateur contrairement à HttpListener) avec
/// authentification par code PIN et cookie de session.
/// </summary>
public sealed class RemoteServer : IDisposable
{
    private const int TokenHours = 12;
    private const int MaxAttempts = 5;
    private const int BlockSeconds = 30;
    private const int MaxBodyBytes = 24 * 1024 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly Lazy<byte[]> GzippedPage = new(() =>
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            var bytes = Encoding.UTF8.GetBytes(RemotePage.Html);
            gzip.Write(bytes, 0, bytes.Length);
        }
        return output.ToArray();
    });

    private readonly Func<RemoteHttpRequest, Task<RemoteHttpResponse>> _api;
    private readonly ConcurrentDictionary<string, DateTime> _tokens = new();
    private readonly Dictionary<string, FailState> _fails = new();
    private readonly object _failGate = new();
    private static readonly object LogGate = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private string _pin;

    private static void Log(string line)
    {
        try
        {
            var path = Path.Combine(AppPaths.DataDir, "remote.log");
            lock (LogGate)
            {
                var info = new FileInfo(path);
                if (info.Exists && info.Length > 512 * 1024)
                {
                    var old = path + ".old";
                    try { File.Delete(old); } catch { /* ignore */ }
                    try { File.Move(path, old); } catch { /* ignore */ }
                }
                File.AppendAllText(path,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + line + Environment.NewLine);
            }
        }
        catch
        {
            // journal facultatif : ne doit jamais gêner la télécommande
        }
    }

    public int Port { get; private set; }
    public bool Running => _listener != null;
    public string Pin => _pin;

    public RemoteServer(string pin, Func<RemoteHttpRequest, Task<RemoteHttpResponse>> api)
    {
        _pin = NormalizePin(pin);
        _api = api;
    }

    public static string NormalizePin(string? pin)
    {
        var digits = new string((pin ?? "").Where(char.IsDigit).ToArray());
        return digits.Length == 6 ? digits : "";
    }

    public static string NewPin()
    {
        var n = RandomNumberGenerator.GetInt32(0, 1_000_000);
        return n.ToString("D6");
    }

    public void SetPin(string pin)
    {
        var normalized = NormalizePin(pin);
        if (normalized.Length != 6) return;
        _pin = normalized;
        _tokens.Clear();
    }

    public static RemoteHttpResponse Json(int status, object payload)
    {
        return new RemoteHttpResponse
        {
            Status = status,
            ContentType = "application/json; charset=utf-8",
            Body = JsonSerializer.Serialize(payload, JsonOptions),
        };
    }

    public int Start(int preferredPort)
    {
        Stop();
        var basePort = Math.Clamp(preferredPort, 1024, 65000);
        for (var offset = 0; offset < 20; offset++)
        {
            var port = basePort + offset;
            if (port > 65535) break;
            try
            {
                var listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                _listener = listener;
                Port = port;
                _cts = new CancellationTokenSource();
                var token = _cts.Token;
                _ = Task.Run(() => AcceptLoopAsync(listener, token));
                return port;
            }
            catch (SocketException)
            {
                // port déjà utilisé : on essaie le suivant
            }
            catch (Exception)
            {
                break;
            }
        }
        return 0;
    }

    public void Stop()
    {
        var cts = _cts;
        _cts = null;
        try { cts?.Cancel(); } catch { /* ignore */ }
        try { cts?.Dispose(); } catch { /* ignore */ }

        var listener = _listener;
        _listener = null;
        try { listener?.Stop(); } catch { /* ignore */ }
        _tokens.Clear();
    }

    public void Dispose() => Stop();

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(ct);
            }
            catch
            {
                break;
            }
            _ = Task.Run(() => HandleClientAsync(client, ct), CancellationToken.None);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                if (client.Client.RemoteEndPoint is not IPEndPoint ep) return;
                var address = ep.Address;
                if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
                if (!IsPrivate(address)) return;

                using var stream = client.GetStream();
                var started = Stopwatch.StartNew();

                // Un navigateur qui tente HTTPS envoie un ClientHello TLS (octet 0x16),
                // pas du HTTP : on ferme tout de suite au lieu de laisser le navigateur
                // attendre notre délai de lecture.
                var first = new byte[1];
                int firstRead;
                using (var firstTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    firstTimeout.CancelAfter(TimeSpan.FromSeconds(5));
                    try
                    {
                        firstRead = await stream.ReadAsync(first.AsMemory(0, 1), firstTimeout.Token);
                    }
                    catch
                    {
                        Log(address + " connexion sans requete (delai)");
                        return;
                    }
                }
                if (firstRead <= 0)
                {
                    Log(address + " connexion vide");
                    return;
                }
                if (first[0] < 0x20 || first[0] > 0x7E)
                {
                    Log(address + " protocole non HTTP (TLS " + first[0].ToString("X2") + ") ferme");
                    return;
                }

                RemoteHttpRequest? request;
                using (var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    readTimeout.CancelAfter(TimeSpan.FromSeconds(40));
                    request = await ReadRequestAsync(stream, first[0], readTimeout.Token);
                }
                if (request == null)
                {
                    Log(address + " requete illisible");
                    return;
                }

                var response = await RouteAsync(request, address);
                using var writeTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                writeTimeout.CancelAfter(TimeSpan.FromSeconds(12));
                await WriteResponseAsync(stream, response, writeTimeout.Token);
                if (request.Path == "/" || request.Path == "/index.html" ||
                    request.Path == "/api/login" || started.ElapsedMilliseconds > 1000)
                {
                    Log(address + " " + request.Method + " " + request.Path + " -> " +
                        response.Status + " en " + started.ElapsedMilliseconds + " ms (" +
                        (response.BodyBytes?.Length ?? response.Body.Length) + " o)");
                }
            }
            catch
            {
                // connexion abandonnée ou requête invalide : on ignore
            }
        }
    }

    private async Task<RemoteHttpResponse> RouteAsync(RemoteHttpRequest request, IPAddress address)
    {
        var path = request.Path;
        var method = request.Method;

        if (method == "GET" && (path == "/" || path == "/index.html"))
        {
            var gzip = request.Headers.TryGetValue("accept-encoding", out var enc) &&
                       enc.Contains("gzip", StringComparison.OrdinalIgnoreCase);
            if (gzip)
            {
                return new RemoteHttpResponse
                {
                    Status = 200,
                    ContentType = "text/html; charset=utf-8",
                    BodyBytes = GzippedPage.Value,
                    Headers =
                    {
                        ["Content-Security-Policy"] = "default-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; img-src 'self' data:; base-uri 'none'; form-action 'self'; frame-ancestors 'none'",
                        ["X-Frame-Options"] = "DENY",
                        ["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()",
                        ["Content-Encoding"] = "gzip",
                        ["Vary"] = "Accept-Encoding",
                    },
                };
            }
            return new RemoteHttpResponse
            {
                Status = 200,
                ContentType = "text/html; charset=utf-8",
                Body = RemotePage.Html,
                Headers =
                {
                    ["Content-Security-Policy"] = "default-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; img-src 'self' data:; base-uri 'none'; form-action 'self'; frame-ancestors 'none'",
                    ["X-Frame-Options"] = "DENY",
                    ["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(), payment=(), usb=()",
                },
            };
        }
        if (method == "GET" && path == "/favicon.ico")
        {
            return new RemoteHttpResponse { Status = 204, ContentType = "image/x-icon", Body = "" };
        }
        if (method == "GET" && path == "/ping")
        {
            return new RemoteHttpResponse { Status = 200, ContentType = "text/plain; charset=utf-8", Body = "ok" };
        }
        if (method == "POST" && path == "/api/login")
        {
            return Login(request, address);
        }
        if (method == "POST" && path == "/api/logout")
        {
            var old = GetCookie(request, "ocx_remote");
            if (!string.IsNullOrEmpty(old)) _tokens.TryRemove(old, out _);
            var resp = Json(200, new { ok = true });
            resp.Headers["Set-Cookie"] = "ocx_remote=; Path=/; HttpOnly; SameSite=Lax; Max-Age=0";
            return resp;
        }

        var token = GetCookie(request, "ocx_remote");
        var now = DateTime.UtcNow;
        if (string.IsNullOrEmpty(token) ||
            !_tokens.TryGetValue(token, out var expiry) ||
            expiry <= now)
        {
            if (!string.IsNullOrEmpty(token)) _tokens.TryRemove(token, out _);
            return Json(401, new { ok = false, error = "auth" });
        }

        if (!path.StartsWith("/api/", StringComparison.Ordinal))
        {
            return Json(404, new { ok = false, error = "introuvable" });
        }

        try
        {
            return await _api(request);
        }
        catch (Exception ex)
        {
            return Json(500, new { ok = false, error = ex.Message });
        }
    }

    private RemoteHttpResponse Login(RemoteHttpRequest request, IPAddress address)
    {
        var key = address.ToString();
        var now = DateTime.UtcNow;
        lock (_failGate)
        {
            if (_fails.TryGetValue(key, out var blocked) && blocked.BlockedUntil > now)
            {
                var wait = Math.Ceiling((blocked.BlockedUntil - now).TotalSeconds);
                return Json(429, new { ok = false, error = "Trop d'essais. Réessayez dans " + wait + " s." });
            }
        }

        var pin = "";
        try
        {
            using var doc = JsonDocument.Parse(request.Body);
            if (doc.RootElement.TryGetProperty("pin", out var p) && p.ValueKind == JsonValueKind.String)
            {
                pin = p.GetString() ?? "";
            }
        }
        catch
        {
            // corps invalide : PIN vide
        }
        pin = new string(pin.Where(char.IsDigit).ToArray());

        var expected = _pin;
        var ok = expected.Length == 6 && pin.Length == 6 &&
                 CryptographicOperations.FixedTimeEquals(
                     Encoding.UTF8.GetBytes(pin), Encoding.UTF8.GetBytes(expected));

        if (!ok)
        {
            var left = 0;
            lock (_failGate)
            {
                _fails.TryGetValue(key, out var state);
                state.Fails++;
                if (state.Fails >= MaxAttempts)
                {
                    state.BlockedUntil = now.AddSeconds(BlockSeconds);
                    state.Fails = 0;
                }
                _fails[key] = state;
                left = Math.Max(0, MaxAttempts - state.Fails - (state.BlockedUntil > now ? MaxAttempts : 0));
            }
            var suffix = left > 0
                ? " (" + left + " essai" + (left > 1 ? "s" : "") + " restant" + (left > 1 ? "s" : "") + ")"
                : " (patientez " + BlockSeconds + " s)";
            return Json(401, new { ok = false, error = "Code PIN incorrect." + suffix });
        }

        lock (_failGate) _fails.Remove(key);
        PruneTokens();

        var token = NewToken();
        _tokens[token] = now.AddHours(TokenHours);
        var resp = Json(200, new { ok = true });
        resp.Headers["Set-Cookie"] =
            "ocx_remote=" + token + "; Path=/; HttpOnly; SameSite=Lax; Max-Age=" + (TokenHours * 3600);
        return resp;
    }

    private void PruneTokens()
    {
        var now = DateTime.UtcNow;
        foreach (var kv in _tokens)
        {
            if (kv.Value <= now) _tokens.TryRemove(kv.Key, out _);
        }
    }

    private static string NewToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private static string? GetCookie(RemoteHttpRequest request, string name)
    {
        if (!request.Headers.TryGetValue("cookie", out var raw) || string.IsNullOrEmpty(raw)) return null;
        foreach (var part in raw.Split(';'))
        {
            var eq = part.IndexOf('=');
            if (eq <= 0) continue;
            var key = part[..eq].Trim();
            if (!string.Equals(key, name, StringComparison.Ordinal)) continue;
            return part[(eq + 1)..].Trim();
        }
        return null;
    }

    private static async Task<RemoteHttpRequest?> ReadRequestAsync(NetworkStream stream, byte firstByte, CancellationToken ct)
    {
        var buffer = new byte[8192];
        using var data = new MemoryStream();
        data.WriteByte(firstByte);
        var headerEnd = -1;
        while (data.Length < 64 * 1024)
        {
            var read = await stream.ReadAsync(buffer, ct);
            if (read <= 0) break;
            data.Write(buffer, 0, read);
            headerEnd = FindHeaderEnd(data.GetBuffer(), (int)data.Length);
            if (headerEnd >= 0) break;
        }
        if (headerEnd < 0) return null;

        var all = data.ToArray();
        var headerText = Encoding.ASCII.GetString(all, 0, headerEnd);
        var lines = headerText.Split("\r\n", StringSplitOptions.None);
        if (lines.Length == 0) return null;

        var parts = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2) return null;
        var method = parts[0].ToUpperInvariant();
        var target = parts[1];
        if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (Uri.TryCreate(target, UriKind.Absolute, out var uri)) target = uri.PathAndQuery;
        }

        var path = target;
        var query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var qIndex = target.IndexOf('?');
        if (qIndex >= 0)
        {
            path = target[..qIndex];
            var qs = target[(qIndex + 1)..];
            foreach (var pair in qs.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = pair.IndexOf('=');
                var k = eq >= 0 ? pair[..eq] : pair;
                var v = eq >= 0 ? pair[(eq + 1)..] : "";
                try
                {
                    query[Uri.UnescapeDataString(k.Replace('+', ' '))] =
                        Uri.UnescapeDataString(v.Replace('+', ' '));
                }
                catch
                {
                    // paramètre mal encodé : ignoré
                }
            }
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i];
            var colon = line.IndexOf(':');
            if (colon <= 0) continue;
            headers[line[..colon].Trim().ToLowerInvariant()] = line[(colon + 1)..].Trim();
        }

        var contentLength = 0;
        if (headers.TryGetValue("content-length", out var cl))
        {
            int.TryParse(cl, out contentLength);
        }
        if (contentLength < 0 || contentLength > MaxBodyBytes) return null;

        var bodyStart = headerEnd + 4;
        var bodyBytes = new byte[contentLength];
        var already = Math.Min(contentLength, all.Length - bodyStart);
        if (already > 0) Buffer.BlockCopy(all, bodyStart, bodyBytes, 0, already);
        var offset = already;
        while (offset < contentLength)
        {
            var read = await stream.ReadAsync(bodyBytes.AsMemory(offset, contentLength - offset), ct);
            if (read <= 0) break;
            offset += read;
        }
        if (offset != contentLength) return null;

        var contentType = headers.TryGetValue("content-type", out var ctHeader) ? ctHeader : "";
        var binaryBody = contentType.StartsWith("application/octet-stream", StringComparison.OrdinalIgnoreCase);
        var body = contentLength > 0 && !binaryBody ? Encoding.UTF8.GetString(bodyBytes, 0, contentLength) : "";

        return new RemoteHttpRequest
        {
            Method = method,
            Path = path,
            Query = query,
            Headers = headers,
            Body = body,
            BodyBytes = binaryBody ? bodyBytes : null,
        };
    }

    private static int FindHeaderEnd(byte[] data, int length)
    {
        for (var i = 0; i + 3 < length; i++)
        {
            if (data[i] == 13 && data[i + 1] == 10 && data[i + 2] == 13 && data[i + 3] == 10)
            {
                return i;
            }
        }
        return -1;
    }

    private static async Task WriteResponseAsync(NetworkStream stream, RemoteHttpResponse response, CancellationToken ct)
    {
        var bodyBytes = response.BodyBytes ?? Encoding.UTF8.GetBytes(response.Body ?? "");
        var sb = new StringBuilder();
        sb.Append("HTTP/1.1 ").Append(response.Status).Append(' ').Append(Reason(response.Status)).Append("\r\n");
        if (response.Status != 204)
        {
            sb.Append("Content-Type: ").Append(response.ContentType).Append("\r\n");
        }
        sb.Append("Content-Length: ").Append(bodyBytes.Length).Append("\r\n");
        sb.Append("Cache-Control: no-store\r\n");
        sb.Append("X-Content-Type-Options: nosniff\r\n");
        sb.Append("Referrer-Policy: no-referrer\r\n");
        sb.Append("Connection: close\r\n");
        foreach (var (key, value) in response.Headers)
        {
            sb.Append(key).Append(": ").Append(value).Append("\r\n");
        }
        sb.Append("\r\n");

        var headerBytes = Encoding.ASCII.GetBytes(sb.ToString());
        await stream.WriteAsync(headerBytes, ct);
        if (response.Status != 204 && bodyBytes.Length > 0)
        {
            await stream.WriteAsync(bodyBytes, ct);
        }
        await stream.FlushAsync(ct);
    }

    private static string Reason(int status) => status switch
    {
        200 => "OK",
        204 => "No Content",
        400 => "Bad Request",
        401 => "Unauthorized",
        404 => "Not Found",
        409 => "Conflict",
        429 => "Too Many Requests",
        500 => "Internal Server Error",
        _ => "Status",
    };

    /// <summary>Vrai pour les adresses locales ou privées (RFC 1918, lien-local, ULA).</summary>
    public static bool IsPrivate(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        if (IPAddress.IsLoopback(ip)) return true;
        var b = ip.GetAddressBytes();
        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            if (b[0] == 10) return true;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
            if (b[0] == 192 && b[1] == 168) return true;
            if (b[0] == 169 && b[1] == 254) return true;
            return false;
        }
        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal) return true;
            if ((b[0] & 0xFE) == 0xFC) return true;
            return false;
        }
        return false;
    }

    private static bool IsVirtualAdapter(NetworkInterface ni)
    {
        var text = (ni.Description ?? "") + " " + (ni.Name ?? "");
        string[] tokens =
        {
            "virtual", "virtualbox", "host-only", "hyper-v", "vethernet", "vmware",
            "wsl", "docker", "bluetooth", "zerotier", "tailscale", "wireguard",
            "openvpn", "tap-windows", "wintun", "vpn", "parallels", "npcap",
        };
        foreach (var token in tokens)
        {
            if (text.Contains(token, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    /// <summary>
    /// Adresse IPv4 privée de la machine pour joindre le PC depuis un téléphone.
    /// On privilégie l'interface qui porte la passerelle par défaut (le vrai
    /// Wi-Fi ou Ethernet du réseau) et on écarte les cartes virtuelles
    /// (VirtualBox, Hyper-V, WSL, VPN...), souvent injoignables depuis le téléphone.
    /// </summary>
    public static string? GetLanAddress()
    {
        try
        {
            var candidates = new List<(int Score, string Ip)>();
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                var props = ni.GetIPProperties();
                var hasGateway = props.GatewayAddresses.Any(g =>
                    g.Address.AddressFamily == AddressFamily.InterNetwork &&
                    !g.Address.Equals(IPAddress.Any) &&
                    !g.Address.Equals(IPAddress.None));
                var typeScore = ni.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet
                    ? 0
                    : 10;
                var virtualScore = IsVirtualAdapter(ni) ? 500 : 0;
                var gatewayScore = hasGateway ? 0 : 200;
                foreach (var ua in props.UnicastAddresses)
                {
                    var ip = ua.Address;
                    if (ip.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (!IsPrivate(ip) || IPAddress.IsLoopback(ip)) continue;
                    var s = ip.ToString();
                    if (s.StartsWith("169.254.", StringComparison.Ordinal)) continue;
                    var netScore = s.StartsWith("192.168.", StringComparison.Ordinal) ? 0
                        : s.StartsWith("10.", StringComparison.Ordinal) ? 1
                        : s.StartsWith("172.", StringComparison.Ordinal) ? 2
                        : 5;
                    candidates.Add((gatewayScore + virtualScore + typeScore + netScore, s));
                }
            }
            return candidates.OrderBy(c => c.Score).Select(c => c.Ip).FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    private struct FailState
    {
        public int Fails;
        public DateTime BlockedUntil;
    }
}
