using System.Text.Json;

namespace LocalDesk.Host.Input;

/// <summary>
/// Parses, validates, and dispatches WebRTC DataChannel input messages.
/// Enforces message length and range constraints.
/// </summary>
public class InputProtocol
{
    private readonly InputService _inputService;
    private readonly TouchInjectionService? _touch;
    private readonly object _sync = new();
    private readonly Dictionary<string, HashSet<string>> _keys = new();
    private readonly Dictionary<string, HashSet<string>> _buttons = new();
    public event Action<string>? OnReplyMessage;
    public event Action<string, string>? OnClientReply;
    private void Reply(string clientId, string json)
    {
        OnReplyMessage?.Invoke(json);
        OnClientReply?.Invoke(clientId, json);
    }

    public InputProtocol(InputService inputService, TouchInjectionService? touch = null)
    {
        _inputService = inputService;
        _touch = touch;
    }

    public void Release(string clientId)
    {
        lock (_sync)
        {
            _touch?.Cancel(clientId);
            if (_keys.Remove(clientId, out var keys)) foreach (var key in keys) _inputService.SendKey(key, "up");
            if (_buttons.Remove(clientId, out var buttons)) foreach (var button in buttons) _inputService.SendMouseButton(button, "up");
        }
    }

    private static void Track(Dictionary<string, HashSet<string>> states, string clientId, string value, string state)
    {
        if (!states.TryGetValue(clientId, out var held)) states[clientId] = held = new();
        if (state == "down") held.Add(value);
        else held.Remove(value);
    }

    public void ProcessMessage(string json, string clientId = "local")
    {
        lock (_sync) ProcessCore(json, clientId);
    }

    private void ProcessCore(string json, string clientId)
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
            if (type != "clipboard.set" && json.Length > 1024) return;

            switch (type)
            {
                case "touch.contact":
                    if (_touch != null && root.TryGetProperty("id", out var idProp) && idProp.TryGetUInt32(out uint id) &&
                        root.TryGetProperty("x", out var tx) && tx.TryGetDouble(out double touchX) &&
                        root.TryGetProperty("y", out var ty) && ty.TryGetDouble(out double touchY) &&
                        root.TryGetProperty("state", out var ts) && ts.ValueKind == JsonValueKind.String)
                    {
                        if (!_touch.Contact(clientId, id, touchX, touchY, ts.GetString()!))
                            Reply(clientId, JsonSerializer.Serialize(new { type = "input.error", message = _touch.LastError }));
                    }
                    break;
                case "touch.keepalive":
                    _touch?.KeepAlive(clientId);
                    break;
                case "input.release":
                    Release(clientId);
                    break;
                case "keyboard.text":
                    if (root.TryGetProperty("text", out var textValue) && textValue.ValueKind == JsonValueKind.String)
                    {
                        var value = textValue.GetString()!;
                        if (value.Length <= 1024 && !_inputService.SendText(value))
                            Reply(clientId, JsonSerializer.Serialize(new { type = "input.error", message = "Windows could not enter text in this application" }));
                    }
                    break;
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
                        if (button is "left" or "right" or "middle" && state is "down" or "up")
                        {
                            Track(_buttons, clientId, button, state);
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
                        if (code != null && code.Length <= 32 && state is "down" or "up")
                        {
                            Track(_keys, clientId, code, state);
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
                    Reply(clientId, replyJson);
                    break;
            }
        }
        catch
        {
            // Discard malformed messages cleanly without breaking the stream
        }
    }
}

