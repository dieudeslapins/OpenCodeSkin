using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace OpenCodeSkin.Core;

/// <summary>Minimal Chrome DevTools Protocol client (JSON over WebSocket).</summary>
public sealed class CdpClient : IAsyncDisposable
{
    private readonly ClientWebSocket _ws;
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> _pending = new();
    private readonly CancellationTokenSource _cts = new();
    private Task? _receiveLoop;
    private int _nextId;
    private bool _closed;

    public event Action? Disconnected;

    /// <summary>URL WebSocket de la cible à laquelle ce client est connecté.</summary>
    public string Endpoint { get; }

    private CdpClient(ClientWebSocket ws, string endpoint)
    {
        _ws = ws;
        Endpoint = endpoint;
    }

    public static async Task<CdpClient> ConnectAsync(string url, CancellationToken ct)
    {
        var ws = new ClientWebSocket();
        await ws.ConnectAsync(new Uri(url), ct);
        var client = new CdpClient(ws, url);
        client._receiveLoop = Task.Run(client.ReceiveLoopAsync);
        return client;
    }

    private async Task ReceiveLoopAsync()
    {
        var buffer = new byte[64 * 1024];
        var sb = new StringBuilder();
        try
        {
            while (_ws.State == WebSocketState.Open && !_cts.IsCancellationRequested)
            {
                var result = await _ws.ReceiveAsync(new ArraySegment<byte>(buffer), _cts.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }
                sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                if (!result.EndOfMessage) continue;

                var text = sb.ToString();
                sb.Clear();
                HandleMessage(text);
            }
        }
        catch
        {
            // socket closed
        }
        finally
        {
            _closed = true;
            foreach (var kv in _pending)
            {
                kv.Value.TrySetException(new InvalidOperationException("CDP connection closed"));
            }
            _pending.Clear();
            Disconnected?.Invoke();
        }
    }

    private void HandleMessage(string text)
    {
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.TryGetProperty("id", out var idEl) && idEl.TryGetInt32(out var id))
            {
                if (_pending.TryRemove(id, out var tcs))
                {
                    if (root.TryGetProperty("error", out var err))
                    {
                        tcs.TrySetException(new InvalidOperationException(err.ToString()));
                    }
                    else if (root.TryGetProperty("result", out var res))
                    {
                        tcs.TrySetResult(res.Clone());
                    }
                    else
                    {
                        tcs.TrySetResult(default);
                    }
                }
            }
        }
        catch
        {
            // ignore malformed frames
        }
    }

    public async Task<JsonElement> SendAsync(string method, object? parameters, CancellationToken ct)
    {
        if (_closed || _ws.State != WebSocketState.Open)
        {
            throw new InvalidOperationException("CDP connection is not open");
        }
        var id = Interlocked.Increment(ref _nextId);
        var tcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;

        var payload = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["id"] = id,
            ["method"] = method,
            ["params"] = parameters ?? new Dictionary<string, object?>(),
        });
        var bytes = Encoding.UTF8.GetBytes(payload);
        await _ws.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
        return await tcs.Task.WaitAsync(ct);
    }

    /// <summary>Evaluates JS and returns a string result (null when the value is not a string).</summary>
    public async Task<string?> EvaluateAsync(string expression, CancellationToken ct)
    {
        var result = await SendAsync("Runtime.evaluate", new
        {
            expression,
            returnByValue = true,
            awaitPromise = true,
            userGesture = true,
        }, ct);

        if (result.TryGetProperty("exceptionDetails", out var ex))
        {
            throw new InvalidOperationException("JS error: " + ex.ToString());
        }
        if (result.TryGetProperty("result", out var r) && r.TryGetProperty("value", out var v))
        {
            return v.ValueKind == JsonValueKind.String ? v.GetString() : v.ToString();
        }
        return null;
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            _cts.Cancel();
            if (_ws.State == WebSocketState.Open)
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(500));
                await _ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", timeout.Token);
            }
        }
        catch
        {
            // ignore
        }
        finally
        {
            _ws.Dispose();
            _cts.Dispose();
        }
    }
}
