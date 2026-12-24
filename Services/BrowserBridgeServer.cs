using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace Catty.Services;

public sealed class BrowserTabEvent
{
    public string Type { get; set; } = string.Empty;
    public int TabId { get; set; }
    public int WindowId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public double TabXFraction { get; set; } = 0.5;
    public bool Active { get; set; }
}

/// <summary>
/// Local WebSocket server on 127.0.0.1 for the Brave Manifest V3 companion extension.
/// Zero external NuGet dependencies required.
/// </summary>
public sealed class BrowserBridgeServer : IDisposable
{
    private readonly int _port;
    private readonly CancellationTokenSource _cts = new();
    private readonly ConcurrentDictionary<Guid, WebSocket> _clients = new();
    private HttpListener? _listener;

    public bool IsConnected => !_clients.IsEmpty;
    public event Action<bool>? ConnectionChanged;
    public event Action<BrowserTabEvent>? TabUpdated;

    public BrowserBridgeServer(int port)
    {
        _port = port;
    }

    public void Start()
    {
        try
        {
            _listener = new HttpListener();
            _listener.Prefixes.Add($"http://127.0.0.1:{_port}/");
            _listener.Start();
            _ = Task.Run(() => AcceptLoopAsync(_cts.Token));
        }
        catch
        {
            // Port may be in use; Win32 fallback remains available.
        }
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener is { IsListening: true })
        {
            try
            {
                var ctx = await _listener.GetContextAsync().ConfigureAwait(false);
                if (!ctx.Request.IsWebSocketRequest)
                {
                    ctx.Response.StatusCode = 200;
                    var bytes = Encoding.UTF8.GetBytes("{\"app\":\"Catty\",\"status\":\"ok\"}");
                    ctx.Response.ContentType = "application/json";
                    await ctx.Response.OutputStream.WriteAsync(bytes, ct).ConfigureAwait(false);
                    ctx.Response.Close();
                    continue;
                }

                var wsCtx = await ctx.AcceptWebSocketAsync(null).ConfigureAwait(false);
                var id = Guid.NewGuid();
                _clients[id] = wsCtx.WebSocket;
                ConnectionChanged?.Invoke(true);
                _ = Task.Run(() => ReceiveLoopAsync(id, wsCtx.WebSocket, ct), ct);
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (HttpListenerException)
            {
                break;
            }
            catch
            {
                // Ignore transient client errors.
            }
        }
    }

    private async Task ReceiveLoopAsync(Guid id, WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[8192];
        try
        {
            while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await socket.ReceiveAsync(buffer, ct).ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                        break;
                    ms.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Close)
                    break;

                var json = Encoding.UTF8.GetString(ms.ToArray());
                var evt = JsonSerializer.Deserialize<BrowserTabEvent>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

                if (evt != null && (evt.Type == "tab_active" || evt.Type == "tab_updated"))
                    TabUpdated?.Invoke(evt);
            }
        }
        catch
        {
            // Client disconnected.
        }
        finally
        {
            _clients.TryRemove(id, out _);
            try { socket.Dispose(); } catch { }
            ConnectionChanged?.Invoke(!_clients.IsEmpty);
        }
    }

    public async Task<bool> SendCloseTabAsync(int tabId, string? reason = null)
    {
        if (_clients.IsEmpty)
            return false;

        var payload = JsonSerializer.Serialize(new
        {
            type = "close_tab",
            tabId,
            reason = reason ?? "Focus mode"
        });
        var bytes = Encoding.UTF8.GetBytes(payload);
        var sentAny = false;

        foreach (var kv in _clients)
        {
            if (kv.Value.State != WebSocketState.Open) continue;
            try
            {
                await kv.Value.SendAsync(bytes, WebSocketMessageType.Text, true, _cts.Token)
                    .ConfigureAwait(false);
                sentAny = true;
            }
            catch
            {
                // Ignore closed client.
            }
        }

        return sentAny;
    }

    public void Dispose()
    {
        _cts.Cancel();
        foreach (var kv in _clients)
        {
            try { kv.Value.Dispose(); } catch { }
        }
        _clients.Clear();
        try { _listener?.Stop(); _listener?.Close(); } catch { }
        _cts.Dispose();
    }
}
