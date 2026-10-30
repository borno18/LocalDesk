using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using LocalDesk.Host.Streaming;

namespace LocalDesk.Host.Server;

/// <summary>
/// Handles WebSocket signaling for WebRTC SDP and ICE exchange.
/// </summary>
public static class SignalingHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static async Task HandleConnection(
        WebSocket ws,
        string clientId,
        WebRtcManager rtcManager)
    {
        var buffer = new byte[8192];

        while (ws.State == WebSocketState.Open)
        {
            var result = await ws.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                CancellationToken.None);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                await ws.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Closing",
                    CancellationToken.None);
                break;
            }

            if (result.MessageType != WebSocketMessageType.Text)
                continue;

            var messageJson = Encoding.UTF8.GetString(buffer, 0, result.Count);

            try
            {
                var message = JsonSerializer.Deserialize<SignalingMessage>(
                    messageJson, JsonOptions);

                if (message == null)
                    continue;

                await HandleMessage(ws, clientId, message, rtcManager);
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"  [Signal] Invalid JSON from {clientId}: {ex.Message}");
                await SendMessage(ws, new SignalingMessage
                {
                    Type = "error",
                    Data = "Invalid message format"
                });
            }
        }
    }

    private static async Task HandleMessage(
        WebSocket ws,
        string clientId,
        SignalingMessage message,
        WebRtcManager rtcManager)
    {
        switch (message.Type)
        {
            case "offer":
                Console.WriteLine($"  [Signal] Received SDP offer from {clientId}");
                var answerResult = await rtcManager.HandleOffer(clientId, message.Sdp!);
                if (answerResult != null)
                {
                    await SendMessage(ws, new SignalingMessage
                    {
                        Type = "answer",
                        Sdp = answerResult
                    });
                    Console.WriteLine($"  [Signal] Sent SDP answer to {clientId}");
                }
                else
                {
                    await SendMessage(ws, new SignalingMessage
                    {
                        Type = "error",
                        Data = "Failed to create answer"
                    });
                }
                break;

            case "candidate":
                Console.WriteLine($"  [Signal] Received ICE candidate from {clientId}");
                if (message.Candidate != null)
                {
                    rtcManager.AddIceCandidate(clientId, message.Candidate);
                }
                break;

            case "ping":
                await SendMessage(ws, new SignalingMessage { Type = "pong" });
                break;

            default:
                Console.WriteLine($"  [Signal] Unknown message type: {message.Type}");
                break;
        }
    }

    public static async Task SendMessage(WebSocket ws, SignalingMessage message)
    {
        if (ws.State != WebSocketState.Open)
            return;

        var json = JsonSerializer.Serialize(message, JsonOptions);
        var bytes = Encoding.UTF8.GetBytes(json);

        await ws.SendAsync(
            new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text,
            endOfMessage: true,
            CancellationToken.None);
    }
}

/// <summary>
/// WebSocket signaling message format.
/// </summary>
public class SignalingMessage
{
    public string Type { get; set; } = "";
    public string? Sdp { get; set; }
    public string? Candidate { get; set; }
    public string? SdpMid { get; set; }
    public int? SdpMLineIndex { get; set; }
    public string? Data { get; set; }
}

