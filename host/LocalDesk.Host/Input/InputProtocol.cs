using System.Text.Json;

namespace LocalDesk.Host.Input;

/// <summary>
/// Parses, validates, and dispatches WebRTC DataChannel input messages.
/// Enforces message length and range constraints.
/// </summary>
public class InputProtocol
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly InputService _inputService;
    public event Action<string>? OnReplyMessage;

    public InputProtocol(InputService inputService)
    {
        _inputService = inputService;
    }

    public void ProcessMessage(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 65536)
            return;

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (!root.TryGetProperty("type", out var typeProp))
                return;

            var type = typeProp.GetString();

            switch (type)
            {
                case "pointer.move":
                    if (root.TryGetProperty("x", out var xProp) && root.TryGetProperty("y", out var yProp))
                    {
                        double x = xProp.GetDouble();
                        double y = yProp.GetDouble();
                        _inputService.MovePointer(x, y);
                    }
                    break;

                case "pointer.button":
                    if (root.TryGetProperty("button", out var btnProp) && root.TryGetProperty("state", out var stateProp))
                    {
                        string? button = btnProp.GetString();
                        string? state = stateProp.GetString();
                        if (button != null && state != null)
                        {
                            _inputService.SendMouseButton(button, state);
                        }
                    }
                    break;

                case "pointer.scroll":
                    double deltaX = root.TryGetProperty("deltaX", out var dxProp) ? dxProp.GetDouble() : 0;
                    double deltaY = root.TryGetProperty("deltaY", out var dyProp) ? dyProp.GetDouble() : 0;
                    _inputService.SendScroll(deltaX, deltaY);
                    break;

                case "keyboard.key":
                    if (root.TryGetProperty("code", out var codeProp) && root.TryGetProperty("state", out var keyStateProp))
                    {
                        string? code = codeProp.GetString();
                        string? state = keyStateProp.GetString();
                        if (code != null && state != null)
                        {
                            _inputService.SendKey(code, state);
                        }
                    }
                    break;

                case "clipboard.set":
                    if (root.TryGetProperty("text", out var textProp))
                    {
                        var text = textProp.GetString();
                        if (text != null)
                        {
                            ClipboardService.SetText(text);
                        }
                    }
                    break;

                case "clipboard.get":
                    var clipText = ClipboardService.GetText() ?? string.Empty;
                    var replyJson = JsonSerializer.Serialize(new
                    {
                        type = "clipboard.data",
                        text = clipText
                    });
                    OnReplyMessage?.Invoke(replyJson);
                    break;
            }
        }
        catch
        {
            // Discard malformed messages cleanly without breaking the stream
        }
    }
}

