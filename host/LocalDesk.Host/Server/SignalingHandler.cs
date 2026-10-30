using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using LocalDesk.Host.Security;
using LocalDesk.Host.Streaming;

namespace LocalDesk.Host.Server;

/// <summary>
/// Handles WebSocket signaling for pairing, authentication, SDP, and ICE exchange.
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
        WebRtcManager rtcManager,
        PairingService pairingService,
        SessionManager sessionManager)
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

                await HandleMessage(ws, clientId, message, rtcManager, pairingService, sessionManager);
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
        WebRtcManager rtcManager,
        PairingService pairingService,
        SessionManager sessionManager)
    {
        switch (message.Type)
        {
            case "pair":
                var pairResult = pairingService.TryPair(message.Code ?? "", message.DeviceName ?? "iPad");
                if (pairResult.Success)
                {
                    sessionManager.AuthorizeSession(clientId, pairResult.DeviceToken);
                    Console.WriteLine($"  [Auth] Client {clientId} successfully paired");
                    await SendMessage(ws, new SignalingMessage
                    {
                        Type = "paired",
                        Token = pairResult.DeviceToken
                    });
                }
                else
                {
                    Console.WriteLine($"  [Auth] Client {clientId} pairing failed: {pairResult.ErrorMessage}");
                    await SendMessage(ws, new SignalingMessage
                    {
                        Type = "pair_error",
                        Data = pairResult.ErrorMessage
                    });
                }
                break;

            case "auth":
                bool isAuthed = sessionManager.AuthorizeSession(clientId, message.Token);
                if (isAuthed)
                {
                    Console.WriteLine($"  [Auth] Client {clientId} session authenticated with token");
                    await SendMessage(ws, new SignalingMessage { Type = "auth_success" });
                }
                else
                {
                    Console.WriteLine($"  [Auth] Client {clientId} invalid session token");
                    await SendMessage(ws, new SignalingMessage
                    {
                        Type = "auth_error",
                        Data = "Session token invalid or revoked. Pairing required."
                    });
                }
                break;

            case "offer":
                // Must be authorized to stream
                if (!sessionManager.IsSessionAuthorized(clientId))
                {
                    Console.WriteLine($"  [Signal] Rejected unauthenticated offer from {clientId}");
                    await SendMessage(ws, new SignalingMessage
                    {
                        Type = "auth_error",
                        Data = "Authentication required before WebRTC negotiation"
                    });
                    return;
                }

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
                if (!sessionManager.IsSessionAuthorized(clientId))
                    return;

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
    public string? Code { get; set; }
    public string? Token { get; set; }
    public string? DeviceName { get; set; }
    public string? Sdp { get; set; }
    public string? Candidate { get; set; }
    public string? SdpMid { get; set; }
    public int? SdpMLineIndex { get; set; }
    public string? Data { get; set; }
}
