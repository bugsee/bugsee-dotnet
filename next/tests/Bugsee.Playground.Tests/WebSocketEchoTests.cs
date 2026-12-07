using System.Net.WebSockets;
using System.Text;
using Bugsee.Playground.Core;
using Xunit;

namespace Bugsee.Playground.Tests;

public class WebSocketEchoTests
{
    private static CancellationToken Ct => new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token;

    [Fact]
    public void Server_listens_on_loopback_and_stops_on_dispose()
    {
        var server = LoopbackWebSocketEchoServer.Start();
        Assert.Equal("ws", server.Url.Scheme);
        Assert.Equal("127.0.0.1", server.Url.Host);
        Assert.True(server.Url.Port > 0);
        Assert.True(server.IsRunning);
        server.Dispose();
        Assert.False(server.IsRunning);
    }

    [Fact]
    public async Task Round_trip_echoes_the_text()
    {
        using var server = LoopbackWebSocketEchoServer.Start();
        Assert.Equal("pg-ws-hello", await WebSocketEcho.RoundTripAsync(server.Url, "pg-ws-hello", Ct));
    }

    [Fact]
    public async Task Binary_frames_and_several_messages_are_echoed_on_one_connection()
    {
        using var server = LoopbackWebSocketEchoServer.Start();
        using var ws = new ClientWebSocket();
        await ws.ConnectAsync(server.Url, Ct);
        for (var i = 0; i < 3; i++)
        {
            var payload = Encoding.UTF8.GetBytes("m" + i);
            await ws.SendAsync(payload, i == 1 ? WebSocketMessageType.Binary : WebSocketMessageType.Text, true, Ct);
            var buf = new byte[64];
            var r = await ws.ReceiveAsync(buf, Ct);
            Assert.Equal(i == 1 ? WebSocketMessageType.Binary : WebSocketMessageType.Text, r.MessageType);
            Assert.Equal("m" + i, Encoding.UTF8.GetString(buf, 0, r.Count));
        }
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", Ct);
        Assert.Equal(WebSocketState.Closed, ws.State);
    }

    [Fact]
    public async Task Two_clients_can_connect_at_once()
    {
        using var server = LoopbackWebSocketEchoServer.Start();
        var both = await Task.WhenAll(WebSocketEcho.RoundTripAsync(server.Url, "a", Ct), WebSocketEcho.RoundTripAsync(server.Url, "b", Ct));
        Assert.Equal(new[] { "a", "b" }, both);
    }
}
