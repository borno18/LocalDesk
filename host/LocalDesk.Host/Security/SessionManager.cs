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
    public event Action<string>? OnSessionRevoked;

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

    public void RevokeDevice(string token)
    {
        _pairingService.RevokeToken(token);

        var matchingClients = _activeSessions
            .Where(kvp => kvp.Value.DeviceToken == token)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var clientId in matchingClients)
        {
            EndSession(clientId);
            OnSessionRevoked?.Invoke(clientId);
        }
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

    public string? GetAuthorizedClientId(string? token) => _pairingService.IsTokenValid(token)
        ? _activeSessions.Values.FirstOrDefault(s => s.DeviceToken == token)?.ClientId : null;

    public int ActiveSessionCount => _activeSessions.Count;
}

