using System.Collections.Concurrent;

namespace LocalDesk.Host.Security;

public record ClientSession(string ClientId, string DeviceToken, DateTime ConnectedAt);

/// <summary>
/// Tracks active streaming sessions and ensures authorized access.
/// </summary>
public class SessionManager
{
    private readonly ConcurrentDictionary<string, ClientSession> _activeSessions = new();
    private readonly PairingService _pairingService;

    public event Action<string, bool>? SessionStateChanged;

    public SessionManager(PairingService pairingService)
    {
        _pairingService = pairingService;
    }

    public bool AuthorizeSession(string clientId, string? token)
    {
        if (!_pairingService.IsTokenValid(token))
            return false;

        var session = new ClientSession(clientId, token!, DateTime.UtcNow);
        _activeSessions[clientId] = session;
        SessionStateChanged?.Invoke(clientId, true);
        return true;
    }

    public void EndSession(string clientId)
    {
        if (_activeSessions.TryRemove(clientId, out _))
        {
            SessionStateChanged?.Invoke(clientId, false);
        }
    }

    public bool IsSessionAuthorized(string clientId)
    {
        return _activeSessions.ContainsKey(clientId);
    }

    public int ActiveSessionCount => _activeSessions.Count;
}

