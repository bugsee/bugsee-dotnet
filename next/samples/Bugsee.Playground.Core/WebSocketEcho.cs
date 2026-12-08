using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;

namespace Bugsee.Playground.Core;

/// <summary>
/// A loopback WebSocket echo server (plain TCP on 127.0.0.1 plus the RFC 6455 handshake), so the WebSocket demo works offline on a device.
/// </summary>
public sealed class LoopbackWebSocketEchoServer : IDisposable
{
    private const string Guid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _cts = new();
    private int _disposed;

    private LoopbackWebSocketEchoServer()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Url = new Uri($"ws://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/");
        IsRunning = true;
        _ = Task.Run(AcceptLoopAsync);
    }

    public Uri Url { get; }

    public bool IsRunning { get; private set; }

    public static LoopbackWebSocketEchoServer Start() => new();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }
        IsRunning = false;
        _cts.Cancel();
        _listener.Stop();
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_cts.Token).ConfigureAwait(false);
            }
            catch
            {
                return;
            }
            _ = Task.Run(() => ServeAsync(client));
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                var key = await ReadHandshakeKeyAsync(stream, _cts.Token).ConfigureAwait(false);
                if (key == null)
                {
                    return;
                }
                var accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + Guid)));
                var response = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(response), _cts.Token).ConfigureAwait(false);

                using var ws = WebSocket.CreateFromStream(stream, isServer: true, subProtocol: null, keepAliveInterval: TimeSpan.FromSeconds(30));
                var buffer = new byte[16 * 1024];
                while (ws.State == WebSocketState.Open)
                {
                    var r = await ws.ReceiveAsync(buffer, _cts.Token).ConfigureAwait(false);
                    if (r.MessageType == WebSocketMessageType.Close)
                    {
                        await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", _cts.Token).ConfigureAwait(false);
                        break;
                    }
                    await ws.SendAsync(new ArraySegment<byte>(buffer, 0, r.Count), r.MessageType, r.EndOfMessage, _cts.Token).ConfigureAwait(false);
                }
            }
            catch
            {
                // A dropped or cancelled connection ends this client only.
            }
        }
    }

    private static async Task<string?> ReadHandshakeKeyAsync(Stream stream, CancellationToken ct)
    {
        var sb = new StringBuilder();
        var one = new byte[1];
        while (sb.Length < 8192)
        {
            if (await stream.ReadAsync(one, ct).ConfigureAwait(false) == 0)
            {
                return null;
            }
            sb.Append((char)one[0]);
            if (sb.Length >= 4 && sb.ToString(sb.Length - 4, 4) == "\r\n\r\n")
            {
                break;
            }
        }
        foreach (var line in sb.ToString().Split("\r\n"))
        {
            if (line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase))
            {
                return line.Substring("Sec-WebSocket-Key:".Length).Trim();
            }
        }
        return null;
    }
}

public static class WebSocketEcho
{
    /// <summary>Connects with <see cref="ClientWebSocket"/>, sends <paramref name="message"/> as text, returns what comes back, and closes.</summary>
    public static async Task<string> RoundTripAsync(Uri url, string message, CancellationToken ct = default)
    {
        using var ws = new ClientWebSocket();
        await ws.ConnectAsync(url, ct).ConfigureAwait(false);
        await ws.SendAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
        var buffer = new byte[16 * 1024];
        var result = await ws.ReceiveAsync(buffer, ct).ConfigureAwait(false);
        var text = Encoding.UTF8.GetString(buffer, 0, result.Count);
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", ct).ConfigureAwait(false);
        return text;
    }
}
