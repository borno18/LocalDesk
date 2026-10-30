using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace LocalDesk.Host.Security;

public record PairingResult(bool Success, string? DeviceToken, string? ErrorMessage);

/// <summary>
/// Manages cryptographic pairing codes and device authentication.
/// </summary>
public class PairingService
{
    private readonly ConcurrentDictionary<string, string> _approvedTokens = new(); // token -> deviceId/name
    private readonly object _codeLock = new();

    private string? _currentCode;
    private DateTime _codeExpiresAt = DateTime.MinValue;
    private int _failedAttempts;
    private const int MaxAttempts = 5;
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    public string CurrentCode
    {
        get
        {
            lock (_codeLock)
            {
                if (_currentCode == null || DateTime.UtcNow > _codeExpiresAt)
                {
                    GenerateNewCode();
                }
                return _currentCode!;
            }
        }
    }

    public string GenerateNewCode()
    {
        lock (_codeLock)
        {
            // 8 characters (4-4 format: ABCD-1234)
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // No ambiguous chars (0, O, 1, I)
            var bytes = new byte[8];
            RandomNumberGenerator.Fill(bytes);

            var codeChars = new char[8];
            for (int i = 0; i < 8; i++)
            {
                codeChars[i] = chars[bytes[i] % chars.Length];
            }

            _currentCode = $"{new string(codeChars, 0, 4)}-{new string(codeChars, 4, 4)}";
            _codeExpiresAt = DateTime.UtcNow.Add(CodeLifetime);
            _failedAttempts = 0;

            return _currentCode;
        }
    }

    public PairingResult TryPair(string code, string deviceName)
    {
        lock (_codeLock)
        {
            if (DateTime.UtcNow > _codeExpiresAt)
            {
                return new PairingResult(false, null, "Pairing code has expired");
            }

            if (_failedAttempts >= MaxAttempts)
            {
                return new PairingResult(false, null, "Too many failed attempts. Code locked.");
            }

            // Normalize code (remove hyphens, uppercase)
            string normalizedInput = code.Replace("-", "").Trim().ToUpperInvariant();
            string normalizedActive = (_currentCode ?? "").Replace("-", "").ToUpperInvariant();

            if (!string.Equals(normalizedInput, normalizedActive, StringComparison.Ordinal))
            {
                _failedAttempts++;
                int remaining = MaxAttempts - _failedAttempts;
                return new PairingResult(false, null, $"Invalid code. {remaining} attempt(s) remaining.");
            }

            // Success: Generate 256-bit cryptographically secure device token
            var tokenBytes = new byte[32];
            RandomNumberGenerator.Fill(tokenBytes);
            string token = Convert.ToHexString(tokenBytes).ToLowerInvariant();

            _approvedTokens[token] = string.IsNullOrWhiteSpace(deviceName) ? "iPad" : deviceName;

            // Invalidate code after successful pairing
            _currentCode = null;
            _codeExpiresAt = DateTime.MinValue;

            return new PairingResult(true, token, null);
        }
    }

    public bool IsTokenValid(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return false;
        return _approvedTokens.ContainsKey(token);
    }

    public bool RevokeToken(string token)
    {
        return _approvedTokens.TryRemove(token, out _);
    }

    public int ApprovedDeviceCount => _approvedTokens.Count;
}

