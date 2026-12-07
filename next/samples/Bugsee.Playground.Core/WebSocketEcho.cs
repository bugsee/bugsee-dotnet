using System.Net.WebSockets;

namespace Bugsee.Playground.Core;

/// <summary>
/// A loopback WebSocket echo server (plain TCP on 127.0.0.1 plus the RFC 6455 handshake), so the WebSocket demo works offline on a device.
/// </summary>
public sealed class LoopbackWebSocketEchoServer : IDisposable
{
    public Uri Url => throw new NotImplementedException();

    public bool IsRunning => throw new NotImplementedException();

    public static LoopbackWebSocketEchoServer Start() => throw new NotImplementedException();

    public void Dispose() => throw new NotImplementedException();
}

public static class WebSocketEcho
{
    /// <summary>Connects with <see cref="ClientWebSocket"/>, sends <paramref name="message"/> as text, returns what comes back, and closes.</summary>
    public static Task<string> RoundTripAsync(Uri url, string message, CancellationToken ct = default) => throw new NotImplementedException();
}
