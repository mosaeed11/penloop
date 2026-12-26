using Microsoft.IdentityModel.JsonWebTokens;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Common;

/// <summary>The signed-in user of the current HTTP request, from the access token's claims.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid? UserId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ? id : null;

    public Guid? SessionId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(JwtRegisteredClaimNames.Sid)?.Value, out var id) ? id : null;

    public string? UserAgent => accessor.HttpContext?.Request.Headers.UserAgent.ToString() is { Length: > 0 } ua ? ua : null;

    public string? IpAddress => accessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public bool IsInRole(string role) => accessor.HttpContext?.User.IsInRole(role) ?? false;
}
