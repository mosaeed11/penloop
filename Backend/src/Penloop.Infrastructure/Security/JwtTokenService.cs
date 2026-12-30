using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Penloop.Domain.Entities;

namespace Penloop.Infrastructure.Security;

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public string SecretKey { get; set; } = "";
    public int AccessTokenMinutes { get; set; } = 30;
    public int RefreshTokenDays { get; set; } = 14;

    public SymmetricSecurityKey SigningKey => new(Encoding.UTF8.GetBytes(SecretKey));
}

public static class PenloopClaims
{
    public const string UserId = "sub";
    public const string SessionId = "sid";
    public const string OrganizationId = "org_id";
    public const string Role = "role";
}

public sealed class JwtTokenService(IOptions<JwtOptions> options, TimeProvider clock)
{
    private readonly JwtOptions _options = options.Value;
    private readonly JsonWebTokenHandler _handler = new();

    public (string Token, DateTime ExpiresAt) CreateAccessToken(User user, Guid sessionId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expiresAt = now.AddMinutes(_options.AccessTokenMinutes);

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new Claim(PenloopClaims.UserId, user.Id.ToString()),
                new Claim(PenloopClaims.SessionId, sessionId.ToString()),
                new Claim(PenloopClaims.OrganizationId, user.OrganizationId.ToString()),
                new Claim(PenloopClaims.Role, user.Role.ToString())
            ]),
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(_options.SigningKey, SecurityAlgorithms.HmacSha256)
        });

        return (token, expiresAt);
    }

    public (string Token, string Hash, DateTime ExpiresAt) CreateRefreshToken()
    {
        var token = SecretHasher.NewToken();
        return (token, SecretHasher.Hash(token), clock.GetUtcNow().UtcDateTime.AddDays(_options.RefreshTokenDays));
    }
}
