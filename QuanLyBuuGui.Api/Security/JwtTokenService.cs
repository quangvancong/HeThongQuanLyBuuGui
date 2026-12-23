using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DuLieuChung.Models;
using Microsoft.Extensions.Options;
using QuanLyBuuGui.Api.Options;

namespace QuanLyBuuGui.Api.Security;

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAtUtc) CreateToken(AppUser user);
    ClaimsPrincipal? ValidateToken(string token);
}

public sealed class JwtTokenService : IJwtTokenService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly JwtOptions _options;
    private readonly byte[] _keyBytes;

    public JwtTokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;
        if (string.IsNullOrWhiteSpace(_options.SigningKey) || Encoding.UTF8.GetByteCount(_options.SigningKey) < 32)
        {
            throw new InvalidOperationException("Jwt:SigningKey must be configured and at least 32 bytes long.");
        }

        _keyBytes = Encoding.UTF8.GetBytes(_options.SigningKey);
    }

    public (string Token, DateTime ExpiresAtUtc) CreateToken(AppUser user)
    {
        var now = DateTimeOffset.UtcNow;
        var expires = now.AddMinutes(Math.Clamp(_options.ExpiresMinutes, 5, 10_080));

        var header = new Dictionary<string, object>
        {
            ["alg"] = "HS256",
            ["typ"] = "JWT"
        };

        var payload = new Dictionary<string, object>
        {
            ["sub"] = user.Id.ToString(),
            ["unique_name"] = user.Username,
            ["name"] = user.FullName,
            ["email"] = user.Email,
            ["role"] = user.Role.ToString(),
            ["iss"] = _options.Issuer,
            ["aud"] = _options.Audience,
            ["iat"] = now.ToUnixTimeSeconds(),
            ["nbf"] = now.ToUnixTimeSeconds(),
            ["exp"] = expires.ToUnixTimeSeconds()
        };

        var headerSegment = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(header, JsonOptions));
        var payloadSegment = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions));
        var unsignedToken = $"{headerSegment}.{payloadSegment}";
        var signature = ComputeHmacSha256(unsignedToken);

        return ($"{unsignedToken}.{signature}", expires.UtcDateTime);
    }

    public ClaimsPrincipal? ValidateToken(string token)
    {
        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        var unsignedToken = $"{parts[0]}.{parts[1]}";
        var expectedSignatureBytes = Encoding.ASCII.GetBytes(ComputeHmacSha256(unsignedToken));
        var actualSignatureBytes = Encoding.ASCII.GetBytes(parts[2]);

        if (expectedSignatureBytes.Length != actualSignatureBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(expectedSignatureBytes, actualSignatureBytes))
        {
            return null;
        }

        try
        {
            var headerDoc = JsonDocument.Parse(Base64UrlDecode(parts[0]));
            using (headerDoc)
            {
                if (!headerDoc.RootElement.TryGetProperty("alg", out var algProp) ||
                    !string.Equals(algProp.GetString(), "HS256", StringComparison.Ordinal))
                {
                    return null;
                }
            }

            using var payloadDoc = JsonDocument.Parse(Base64UrlDecode(parts[1]));
            var root = payloadDoc.RootElement;

            var nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (!root.TryGetProperty("exp", out var expProp) || expProp.GetInt64() <= nowUnix)
            {
                return null;
            }

            if (root.TryGetProperty("nbf", out var nbfProp) && nbfProp.GetInt64() > nowUnix + 60)
            {
                return null;
            }

            if (!root.TryGetProperty("iss", out var issProp) ||
                !string.Equals(issProp.GetString(), _options.Issuer, StringComparison.Ordinal))
            {
                return null;
            }

            if (!root.TryGetProperty("aud", out var audProp) ||
                !string.Equals(audProp.GetString(), _options.Audience, StringComparison.Ordinal))
            {
                return null;
            }

            var claims = new List<Claim>();
            AddClaimIfPresent(claims, root, "sub", ClaimTypes.NameIdentifier);
            AddClaimIfPresent(claims, root, "unique_name", ClaimTypes.Name);
            AddClaimIfPresent(claims, root, "name", "full_name");
            AddClaimIfPresent(claims, root, "email", ClaimTypes.Email);
            AddClaimIfPresent(claims, root, "role", ClaimTypes.Role);

            if (claims.Count == 0)
            {
                return null;
            }

            var identity = new ClaimsIdentity(claims, JwtAuthenticationHandler.SchemeName);
            return new ClaimsPrincipal(identity);
        }
        catch
        {
            return null;
        }
    }

    private string ComputeHmacSha256(string value)
    {
        using var hmac = new HMACSHA256(_keyBytes);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(value));
        return Base64UrlEncode(hash);
    }

    private static void AddClaimIfPresent(List<Claim> claims, JsonElement root, string jsonName, string claimType)
    {
        if (root.TryGetProperty(jsonName, out var prop))
        {
            var value = prop.GetString();
            if (!string.IsNullOrWhiteSpace(value))
            {
                claims.Add(new Claim(claimType, value));
            }
        }
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input
            .Replace('-', '+')
            .Replace('_', '/');

        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }

        return Convert.FromBase64String(padded);
    }
}
