using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;
using OpenCodeSkin.Core;
using QRCoder;

namespace OpenCodeSkin;

public partial class MainWindow
{
    private RemoteServer? _remoteServer;
    private string _remoteUrl = "";
    private string _qrUrl = "";
    private readonly SemaphoreSlim _remoteLock = new(1, 1);

    // ------------------------------------------------------------------ ui

    private void WireRemoteUi()
    {
        RemoteToggle.Click += (_, _) =>
        {
            if (!_ready) return;
            if (RemoteToggle.IsChecked == true)
            {
                if (RemoteServer.NormalizePin(_config.RemotePin).Length != 6)
                {
                    _config.RemotePin = RemoteServer.NewPin();
                }
                _config.RemoteEnabled = true;
                StartRemoteServer();
                if (_remoteServer == null)
                {
                    _config.RemoteEnabled = false;
                    RemoteToggle.IsChecked = false;
                    SetStatus(StatusKind.Warn, "Télécommande : impossible d'ouvrir un port réseau");
                }
                else
                {
                    SaveConfig();
                    SetStatus(StatusKind.Ok, "Télécommande active");
                }
            }
            else
            {
                _config.RemoteEnabled = false;
                StopRemoteServer();
                SaveConfig();
                SetStatus(StatusKind.Idle, "Télécommande désactivée");
            }
            RefreshRemoteUi();
        };

        RemoteNewPinBtn.Click += (_, _) =>
        {
            if (!_ready) return;
            _config.RemotePin = RemoteServer.NewPin();
            _remoteServer?.SetPin(_config.RemotePin);
            SaveConfig();
            RefreshRemoteUi();
            SetStatus(StatusKind.Ok, "Nouveau code PIN généré");
        };

        RemoteCopyBtn.Click += (_, _) =>
        {
            if (string.IsNullOrEmpty(_remoteUrl)) return;
            try
            {
                Clipboard.SetText(_remoteUrl);
                SetStatus(StatusKind.Ok, "Adresse copiée : " + _remoteUrl);
            }
            catch
            {
                // presse-papiers indisponible : sans conséquence
            }
        };
    }

    private void StartRemoteIfEnabled()
    {
        if (!_config.RemoteEnabled) return;
        StartRemoteServer();
        RefreshRemoteUi();
    }

    private void SyncRemoteServer()
    {
        if (_config.RemoteEnabled) StartRemoteServer();
        else StopRemoteServer();
        RefreshRemoteUi();
    }

    private void StartRemoteServer()
    {
        if (_remoteServer is { Running: true }) return;
        StopRemoteServer();

        if (RemoteServer.NormalizePin(_config.RemotePin).Length != 6)
        {
            _config.RemotePin = RemoteServer.NewPin();
        }
        var server = new RemoteServer(_config.RemotePin, OnRemoteApiAsync);
        var port = server.Start(_config.RemotePort);
        if (port == 0)
        {
            server.Dispose();
            return;
        }
        _remoteServer = server;
    }

    private void StopRemoteServer()
    {
        var server = _remoteServer;
        _remoteServer = null;
        if (server == null) return;
        try { server.Dispose(); } catch { /* ignore */ }
    }

    private void RefreshRemoteUi()
    {
        if (RemoteOptions == null) return;
        RemoteOptions.Visibility = _config.RemoteEnabled ? Visibility.Visible : Visibility.Collapsed;
        var pin = RemoteServer.NormalizePin(_config.RemotePin);
        RemotePinText.Text = pin.Length == 6 ? pin[..3] + " " + pin[3..] : "— — — — — —";

        var running = _remoteServer is { Running: true };
        if (running)
        {
            var port = _remoteServer!.Port;
            var ip = RemoteServer.GetLanAddress();
            _remoteUrl = ip != null ? "http://" + ip + ":" + port + "/" : "";
            RemoteUrlBox.Text = ip != null ? _remoteUrl : "http://<ip-du-pc>:" + port + "/";
            RemoteStatusText.Text = "Active · port " + port + " · réseau local uniquement";
            RemoteWarnText.Text = ip != null
                ? "Ouvre l'adresse (ou scanne le QR code) depuis le téléphone connecté au même Wi-Fi, puis saisis le code PIN."
                : "Aucune adresse réseau local détectée : vérifie que le PC est connecté au Wi-Fi ou au câble.";
            if (_remoteUrl.Length > 0)
            {
                RemoteQrImage.Visibility = Visibility.Visible;
                if (!string.Equals(_qrUrl, _remoteUrl, StringComparison.Ordinal))
                {
                    _qrUrl = _remoteUrl;
                    UpdateRemoteQr(_remoteUrl);
                }
            }
            else
            {
                RemoteQrImage.Visibility = Visibility.Collapsed;
            }
        }
        else
        {
            _remoteUrl = "";
            _qrUrl = "";
            RemoteUrlBox.Text = "—";
            RemoteStatusText.Text = "Arrêtée";
            RemoteQrImage.Visibility = Visibility.Collapsed;
            RemoteWarnText.Text = "Réseau local uniquement, sans tunnel : le téléphone doit être sur le même Wi-Fi ou réseau que le PC. Un code PIN à 6 chiffres protège l'accès.";
        }
    }

    private void UpdateRemoteQr(string url)
    {
        try
        {
            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
            var png = new PngByteQRCode(data);
            var bytes = png.GetGraphic(
                6,
                new byte[] { 0x0d, 0x0e, 0x13, 0xff },
                new byte[] { 0xff, 0xff, 0xff, 0xff },
                true);
            using var stream = new MemoryStream(bytes);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            RemoteQrImage.Source = image;
        }
        catch
        {
            RemoteQrImage.Visibility = Visibility.Collapsed;
        }
    }

    // ------------------------------------------------------------------ api

    private Task<RemoteHttpResponse> OnRemoteApiAsync(RemoteHttpRequest request)
    {
        return Dispatcher.InvokeAsync(() => HandleRemoteApiAsync(request)).Task.Unwrap();
    }

    private async Task<RemoteHttpResponse> HandleRemoteApiAsync(RemoteHttpRequest request)
    {
        try
        {
            switch (request.Path)
            {
                case "/api/state":
                    return StateResponse(await SnapshotAsync());
                case "/api/select":
                    return await HandleRemoteSelectAsync(request);
                case "/api/send":
                    return await HandleRemoteSendAsync(request);
                case "/api/answer":
                    return await HandleRemoteAnswerAsync(request);
                case "/api/dismiss":
                    return await HandleRemoteDismissAsync();
                case "/api/stop":
                    return await HandleRemoteStopAsync();
                case "/api/models":
                    return await HandleRemoteModelsAsync();
                case "/api/model":
                    return await HandleRemoteModelAsync(request);
                case "/api/attach":
                    return await HandleRemoteAttachAsync(request);
                case "/api/detach":
                    return await HandleRemoteDetachAsync(request);
                default:
                    return RemoteServer.Json(404, new { ok = false, error = "introuvable" });
            }
        }
        catch (Exception ex)
        {
            return RemoteServer.Json(500, new { ok = false, error = ex.Message });
        }
    }

    private static RemoteHttpResponse StateResponse(JsonElement state)
    {
        return new RemoteHttpResponse
        {
            Status = 200,
            ContentType = "application/json; charset=utf-8",
            Body = state.GetRawText(),
        };
    }

    private static readonly JsonElement OfflineState = JsonSerializer.Deserialize<JsonElement>(
        "{\"ok\":true,\"connected\":false,\"sessions\":[],\"activeId\":\"\",\"messages\":[],\"question\":null,\"busy\":false,\"hasComposer\":false,\"model\":\"\",\"variant\":\"\",\"attachments\":[]}");

    private async Task<JsonElement> SnapshotAsync()
    {
        var client = _client;
        if (client == null) return OfflineState;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            var raw = await client.EvaluateAsync(RemoteControl.StateScript, cts.Token);
            if (string.IsNullOrWhiteSpace(raw)) return OfflineState;
            using var doc = JsonDocument.Parse(raw);
            return doc.RootElement.Clone();
        }
        catch
        {
            return OfflineState;
        }
    }

    private async Task<string?> EvalRemoteAsync(string script, int timeoutSeconds = 12)
    {
        await _remoteLock.WaitAsync();
        try
        {
            var client = _client;
            if (client == null) return null;
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            return await client.EvaluateAsync(script, cts.Token);
        }
        catch
        {
            return null;
        }
        finally
        {
            _remoteLock.Release();
        }
    }

    private async Task<RemoteHttpResponse> HandleRemoteSelectAsync(RemoteHttpRequest request)
    {
        var body = ParseBody(request.Body);
        var id = GetString(body, "id");
        if (string.IsNullOrWhiteSpace(id))
        {
            return RemoteServer.Json(400, new { ok = false, error = "Session manquante" });
        }
        if (_client == null)
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté", state = await SnapshotAsync() });
        }

        var raw = await EvalRemoteAsync(RemoteControl.SelectScript(id), 14);
        if (raw == null)
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté", state = await SnapshotAsync() });
        }
        var ok = false;
        var error = "";
        try
        {
            using var doc = JsonDocument.Parse(raw);
            ok = doc.RootElement.TryGetProperty("ok", out var o) && o.ValueKind == JsonValueKind.True;
            if (doc.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String)
            {
                error = e.GetString() ?? "";
            }
        }
        catch
        {
            // réponse inattendue
        }
        if (!ok && string.IsNullOrEmpty(error)) error = "Sélection impossible";
        return RemoteServer.Json(200, new { ok, error, state = await SnapshotAsync() });
    }

    private async Task<RemoteHttpResponse> HandleRemoteAnswerAsync(RemoteHttpRequest request)
    {
        var body = ParseBody(request.Body);
        var picks = GetIntArray(body, "pick");
        var text = GetString(body, "text");
        var advance = GetBool(body, "advance", true);

        var error = await AnswerQuestionAsync(picks, text, advance);
        var state = await SnapshotAsync();
        if (!string.IsNullOrEmpty(error))
        {
            return RemoteServer.Json(200, new { ok = false, error, state });
        }
        return RemoteServer.Json(200, new { ok = true, state });
    }

    private async Task<string> AnswerQuestionAsync(int[] picks, string? text, bool advance)
    {
        await _remoteLock.WaitAsync();
        try
        {
            var client = _client;
            if (client == null) return "OpenCode n'est pas connecté";
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(16));

            if (picks.Length > 0)
            {
                var picked = await client.EvaluateAsync(RemoteControl.PickScript(picks), cts.Token);
                if (picked == "none") return "Aucune question en attente";
                if (picked != "ok") return "Impossible de sélectionner cette réponse";
            }

            if (!string.IsNullOrWhiteSpace(text))
            {
                var filled = await client.EvaluateAsync(RemoteControl.FillCustomScript(text.Trim()), cts.Token);
                if (filled == "none") return "Aucune question en attente";
                if (filled == "no-custom") return "Cette question n'accepte pas de réponse libre";
                if (filled == "no-input") return "Champ de réponse introuvable";
            }

            if (advance)
            {
                await Task.Delay(160);
                var submitted = await client.EvaluateAsync(RemoteControl.AdvanceScript, cts.Token);
                if (submitted == "none") return ""; // la question a déjà avancé
                if (submitted == "disabled") return "Sélectionne une réponse avant de valider";
                if (submitted == "no-advance") return "Bouton de validation introuvable";
                await Task.Delay(220);
            }
            return "";
        }
        catch (Exception ex)
        {
            return "Erreur : " + ex.Message;
        }
        finally
        {
            _remoteLock.Release();
        }
    }

    private async Task<RemoteHttpResponse> HandleRemoteDismissAsync()
    {
        var raw = await EvalRemoteAsync(RemoteControl.DismissScript, 8);
        var state = await SnapshotAsync();
        if (raw == null)
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté", state });
        }
        if (raw == "ok") return RemoteServer.Json(200, new { ok = true, state });
        if (raw == "none") return RemoteServer.Json(200, new { ok = false, error = "Aucune question en attente", state });
        if (raw == "no-button") return RemoteServer.Json(200, new { ok = false, error = "Bouton Refuser introuvable", state });
        return RemoteServer.Json(200, new { ok = false, error = "Impossible de refuser la question", state });
    }

    private async Task<RemoteHttpResponse> HandleRemoteStopAsync()
    {
        var raw = await EvalRemoteAsync(RemoteControl.StopScript, 8);
        var state = await SnapshotAsync();
        if (raw == null)
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté", state });
        }
        if (raw == "ok") return RemoteServer.Json(200, new { ok = true, state });
        if (raw == "idle") return RemoteServer.Json(200, new { ok = false, error = "Aucune réponse en cours", state });
        return RemoteServer.Json(200, new { ok = false, error = "Arrêt impossible", state });
    }

    private async Task<RemoteHttpResponse> HandleRemoteModelsAsync()
    {
        if (_client == null)
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté" });
        }
        var raw = await EvalRemoteAsync(RemoteControl.ModelsScript, 14);
        if (string.IsNullOrWhiteSpace(raw))
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté" });
        }
        try
        {
            using var doc = JsonDocument.Parse(raw);
            return RemoteServer.Json(200, doc.RootElement.Clone());
        }
        catch
        {
            return RemoteServer.Json(200, new { ok = false, error = "Liste des modèles indisponible" });
        }
    }

    private async Task<RemoteHttpResponse> HandleRemoteModelAsync(RemoteHttpRequest request)
    {
        var body = ParseBody(request.Body);
        var name = (GetString(body, "name") ?? GetString(body, "model") ?? "").Trim();
        if (name.Length == 0)
        {
            return RemoteServer.Json(400, new { ok = false, error = "Modèle manquant" });
        }
        if (name.Length > 200) name = name[..200];
        if (_client == null)
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté", state = await SnapshotAsync() });
        }

        var raw = await EvalRemoteAsync(RemoteControl.SelectModelScript(name), 16);
        if (raw == null)
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté", state = await SnapshotAsync() });
        }
        var ok = false;
        var error = "";
        try
        {
            using var doc = JsonDocument.Parse(raw);
            ok = doc.RootElement.TryGetProperty("ok", out var o) && o.ValueKind == JsonValueKind.True;
            if (doc.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String)
            {
                error = e.GetString() ?? "";
            }
        }
        catch
        {
            // réponse inattendue
        }
        if (!ok && string.IsNullOrEmpty(error)) error = "Sélection du modèle impossible";
        return RemoteServer.Json(200, new { ok, error, state = await SnapshotAsync() });
    }

    private const long MaxRemoteUploadBytes = 20L * 1024 * 1024;
    private const int MaxRemoteAttachments = 12;

    private async Task<RemoteHttpResponse> HandleRemoteAttachAsync(RemoteHttpRequest request)
    {
        var rawName = request.Query.TryGetValue("name", out var n) ? n : "";
        var safeName = SanitizeUploadName(rawName);
        var bytes = request.BodyBytes;
        if (bytes == null || bytes.Length == 0)
        {
            return RemoteServer.Json(400, new { ok = false, error = "Fichier vide" });
        }
        if (bytes.Length > MaxRemoteUploadBytes)
        {
            return RemoteServer.Json(400, new { ok = false, error = "Fichier trop volumineux (20 Mo maximum)" });
        }
        if (_client == null)
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté", state = await SnapshotAsync() });
        }

        var pre = await SnapshotAsync();
        if (pre.TryGetProperty("attachments", out var attEl) && attEl.ValueKind == JsonValueKind.Array &&
            attEl.GetArrayLength() >= MaxRemoteAttachments)
        {
            return RemoteServer.Json(200, new { ok = false, error = "Trop de pièces jointes (" + MaxRemoteAttachments + " maximum)", state = pre });
        }

        string? folder = null;
        try
        {
            var root = Path.Combine(AppPaths.DataDir, "remote-uploads");
            Directory.CreateDirectory(root);
            PruneRemoteUploads(root);
            folder = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, safeName);
            await File.WriteAllBytesAsync(path, bytes);

            var error = await AttachRemoteFileAsync(path);
            if (!string.IsNullOrEmpty(error))
            {
                TryDeleteDirectory(folder);
                return RemoteServer.Json(200, new { ok = false, error, state = await SnapshotAsync() });
            }
            return RemoteServer.Json(200, new { ok = true, state = await SnapshotAsync() });
        }
        catch (Exception ex)
        {
            if (folder != null) TryDeleteDirectory(folder);
            return RemoteServer.Json(200, new { ok = false, error = "Import impossible : " + ex.Message, state = await SnapshotAsync() });
        }
    }

    private async Task<string> AttachRemoteFileAsync(string filePath)
    {
        await _remoteLock.WaitAsync();
        try
        {
            var client = _client;
            if (client == null) return "OpenCode n'est pas connecté";
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            var beforeRaw = await client.EvaluateAsync(
                "document.querySelectorAll('[data-component=\"composer-attachments\"] [data-component=\"attachment-card\"]').length", cts.Token);
            if (!int.TryParse(beforeRaw, out var before)) before = 0;

            var probe = await client.SendAsync("Runtime.evaluate", new
            {
                expression = RemoteControl.AttachInputProbeScript,
                returnByValue = false,
                userGesture = true,
            }, cts.Token);
            string? objectId = null;
            if (probe.TryGetProperty("result", out var probeResult) &&
                probeResult.TryGetProperty("objectId", out var oid) &&
                oid.ValueKind == JsonValueKind.String)
            {
                objectId = oid.GetString();
            }
            if (string.IsNullOrEmpty(objectId)) return "Champ de pièce jointe introuvable";

            await client.SendAsync("DOM.setFileInputFiles", new { objectId, files = new[] { filePath } }, cts.Token);
            var waited = await client.EvaluateAsync(RemoteControl.AttachWaitScript(before), cts.Token);
            if (waited == "ok") return "";
            return "Pièce jointe non ajoutée";
        }
        catch (Exception ex)
        {
            return "Import impossible : " + ex.Message;
        }
        finally
        {
            _remoteLock.Release();
        }
    }

    private async Task<RemoteHttpResponse> HandleRemoteDetachAsync(RemoteHttpRequest request)
    {
        var body = ParseBody(request.Body);
        var index = GetInt(body, "index", -1);
        if (index < 0 || index > 100)
        {
            return RemoteServer.Json(400, new { ok = false, error = "Pièce jointe manquante" });
        }
        var raw = await EvalRemoteAsync(RemoteControl.DetachScript(index), 8);
        var state = await SnapshotAsync();
        if (raw == null)
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté", state });
        }
        if (raw == "ok") return RemoteServer.Json(200, new { ok = true, state });
        if (raw == "none") return RemoteServer.Json(200, new { ok = false, error = "Pièce jointe introuvable", state });
        if (raw == "no-button") return RemoteServer.Json(200, new { ok = false, error = "Bouton de suppression introuvable", state });
        return RemoteServer.Json(200, new { ok = false, error = "Impossible de retirer la pièce jointe", state });
    }

    private static string SanitizeUploadName(string? raw)
    {
        var name = (raw ?? "").Replace('\\', '/');
        var slash = name.LastIndexOf('/');
        if (slash >= 0) name = name[(slash + 1)..];
        name = name.Trim().TrimEnd('.');
        if (name.Length == 0) name = "fichier";
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder();
        foreach (var ch in name)
        {
            if (Array.IndexOf(invalid, ch) >= 0 || char.IsControl(ch)) sb.Append('_');
            else sb.Append(ch);
        }
        name = sb.ToString().Trim();
        if (name.Length == 0) name = "fichier";
        if (name.Length > 120)
        {
            var ext = Path.GetExtension(name);
            if (ext.Length > 20) ext = "";
            name = name[..(120 - ext.Length)] + ext;
        }
        string[] reserved =
        {
            "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };
        var stem = name.Split('.')[0].ToUpperInvariant();
        if (Array.IndexOf(reserved, stem) >= 0) name = "_" + name;
        return name;
    }

    private static void PruneRemoteUploads(string root)
    {
        try
        {
            var cutoff = DateTime.UtcNow.AddHours(-48);
            foreach (var dir in Directory.GetDirectories(root))
            {
                try
                {
                    if (Directory.GetCreationTimeUtc(dir) < cutoff && Directory.GetLastWriteTimeUtc(dir) < cutoff)
                    {
                        Directory.Delete(dir, true);
                    }
                }
                catch
                {
                    // dossier encore utilisé : on réessaiera plus tard
                }
            }
        }
        catch
        {
            // nettoyage facultatif
        }
    }

    private static void TryDeleteDirectory(string dir)
    {
        try { Directory.Delete(dir, true); } catch { /* ignore */ }
    }

    private async Task<RemoteHttpResponse> HandleRemoteSendAsync(RemoteHttpRequest request)
    {
        var body = ParseBody(request.Body);
        var text = (GetString(body, "text") ?? "").Trim();
        if (text.Length == 0)
        {
            return RemoteServer.Json(400, new { ok = false, error = "Message vide" });
        }
        if (text.Length > 30000) text = text[..30000];

        var ids = GetStringArray(body, "ids")
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal)
            .Take(12)
            .ToList();
        if (ids.Count == 0)
        {
            return RemoteServer.Json(400, new { ok = false, error = "Aucune session cible" });
        }
        if (_client == null)
        {
            return RemoteServer.Json(200, new { ok = false, error = "OpenCode n'est pas connecté", state = await SnapshotAsync() });
        }

        var before = await SnapshotAsync();
        var titles = new Dictionary<string, string>(StringComparer.Ordinal);
        if (before.TryGetProperty("sessions", out var sessionsEl) && sessionsEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var s in sessionsEl.EnumerateArray())
            {
                var sid = GetString(s, "id");
                if (!string.IsNullOrEmpty(sid)) titles[sid] = GetString(s, "title") ?? "";
            }
        }
        var originalActive = GetString(before, "activeId") ?? "";

        var results = new List<object>();
        var succeeded = false;

        await _remoteLock.WaitAsync();
        try
        {
            foreach (var id in ids)
            {
                var title = titles.TryGetValue(id, out var t) ? t : "";
                var client = _client;
                if (client == null)
                {
                    results.Add(new { id, title, ok = false, error = "OpenCode déconnecté" });
                    continue;
                }
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(18));

                    var selectRaw = await client.EvaluateAsync(RemoteControl.SelectScript(id), cts.Token);
                    if (!IsOkJson(selectRaw))
                    {
                        results.Add(new { id, title, ok = false, error = "Session introuvable" });
                        continue;
                    }

                    var ready = await client.EvaluateAsync(RemoteControl.ReadyScript, cts.Token);
                    if (ready == "missing")
                    {
                        results.Add(new { id, title, ok = false, error = "Barre de saisie introuvable" });
                        continue;
                    }
                    if (ready == "busy")
                    {
                        results.Add(new { id, title, ok = false, error = "Session occupée" });
                        continue;
                    }

                    var existing = await client.EvaluateAsync(RemoteControl.EditorTextScript, cts.Token) ?? "";
                    if (!string.IsNullOrWhiteSpace(existing))
                    {
                        await client.EvaluateAsync(RemoteControl.ClearDraftScript, cts.Token);
                        await Task.Delay(90);
                        var afterClear = await client.EvaluateAsync(RemoteControl.EditorTextScript, cts.Token) ?? "";
                        if (!string.IsNullOrWhiteSpace(afterClear))
                        {
                            results.Add(new { id, title, ok = false, error = "Brouillon non effacé" });
                            continue;
                        }
                    }

                    await client.EvaluateAsync(RemoteControl.FocusEditorScript, cts.Token);
                    await Task.Delay(80);
                    await client.SendAsync("Input.insertText", new { text }, cts.Token);
                    await Task.Delay(140);
                    var inserted = await client.EvaluateAsync(RemoteControl.EditorTextScript, cts.Token) ?? "";
                    if (string.IsNullOrWhiteSpace(inserted))
                    {
                        await Task.Delay(50);
                        inserted = await client.EvaluateAsync(RemoteControl.InsertFallbackScript(text), cts.Token) ?? "";
                        await Task.Delay(120);
                    }
                    if (string.IsNullOrWhiteSpace(inserted))
                    {
                        results.Add(new { id, title, ok = false, error = "Saisie refusée par OpenCode" });
                        continue;
                    }

                    var submit = await client.EvaluateAsync(RemoteControl.SubmitScript, cts.Token);
                    if (submit == "busy")
                    {
                        await client.EvaluateAsync(RemoteControl.ClearDraftScript, cts.Token);
                        results.Add(new { id, title, ok = false, error = "Session occupée" });
                        continue;
                    }
                    if (submit != "ok")
                    {
                        await client.EvaluateAsync(RemoteControl.ClearDraftScript, cts.Token);
                        results.Add(new { id, title, ok = false, error = "Envoi impossible" });
                        continue;
                    }

                    succeeded = true;
                    results.Add(new { id, title, ok = true, error = "" });
                    await Task.Delay(280);
                }
                catch (Exception ex)
                {
                    results.Add(new { id, title, ok = false, error = ex.Message });
                }
            }

            // Envoi multiple : on remet la session d'origine au premier plan.
            if (ids.Count > 1 && !string.IsNullOrEmpty(originalActive) && _client != null)
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    await _client.EvaluateAsync(RemoteControl.SelectScript(originalActive), cts.Token);
                }
                catch
                {
                    // la session d'origine a peut-être été fermée
                }
            }
        }
        finally
        {
            _remoteLock.Release();
        }

        var state = await SnapshotAsync();
        return RemoteServer.Json(200, new { ok = succeeded, results, state });
    }

    // ------------------------------------------------------------------ json

    private static bool IsOkJson(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return false;
        try
        {
            using var doc = JsonDocument.Parse(raw);
            return doc.RootElement.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True;
        }
        catch
        {
            return false;
        }
    }

    private static JsonElement? ParseBody(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            return doc.RootElement.Clone();
        }
        catch
        {
            return null;
        }
    }

    private static string? GetString(JsonElement? element, string name)
    {
        if (element is not { } el || el.ValueKind != JsonValueKind.Object) return null;
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.String) return null;
        return prop.GetString();
    }

    private static bool GetBool(JsonElement? element, string name, bool fallback)
    {
        if (element is not { } el || el.ValueKind != JsonValueKind.Object) return fallback;
        if (!el.TryGetProperty(name, out var prop)) return fallback;
        return prop.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => fallback,
        };
    }

    private static int GetInt(JsonElement? element, string name, int fallback)
    {
        if (element is not { } el || el.ValueKind != JsonValueKind.Object) return fallback;
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Number) return fallback;
        return prop.TryGetInt32(out var n) ? n : fallback;
    }

    private static int[] GetIntArray(JsonElement? element, string name)
    {
        var list = new List<int>();
        if (element is not { } el || el.ValueKind != JsonValueKind.Object) return Array.Empty<int>();
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Array) return Array.Empty<int>();
        foreach (var item in prop.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var n) && n >= 0 && n < 100)
            {
                list.Add(n);
            }
        }
        return list.Distinct().Take(20).ToArray();
    }

    private static string[] GetStringArray(JsonElement? element, string name)
    {
        var list = new List<string>();
        if (element is not { } el || el.ValueKind != JsonValueKind.Object) return Array.Empty<string>();
        if (!el.TryGetProperty(name, out var prop) || prop.ValueKind != JsonValueKind.Array) return Array.Empty<string>();
        foreach (var item in prop.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var s = item.GetString();
                if (!string.IsNullOrWhiteSpace(s)) list.Add(s);
            }
        }
        return list.ToArray();
    }
}
