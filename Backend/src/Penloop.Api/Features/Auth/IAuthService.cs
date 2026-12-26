using Penloop.Infrastructure.Common;

namespace Penloop.Api.Features.Auth;

/// <summary>Who is calling: taken from the HTTP request, stored with sessions and login attempts.</summary>
public sealed record ClientInfo(string? IpAddress, string? UserAgent);

/// <summary>A new or rotated session. The refresh token is returned once and only its hash is stored.</summary>
public sealed record IssuedTokens(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);

public enum AuthError
{
    Validation,
    EmailTaken,
    LegalVersionMismatch,
    InvalidCredentials,
    TooManyAttempts,
    InvalidMfa,
    InvalidRefreshToken,
    InvalidResetToken,
    AccountSuspended
}

public sealed class AuthResult<T>
{
    private AuthResult(T? value, AuthError? error, IReadOnlyDictionary<string, string[]>? details)
    {
        Value = value;
        Error = error;
        Details = details;
    }

    public T? Value { get; }
    public AuthError? Error { get; }

    /// <summary>Field errors, for example Identity's password rules.</summary>
    public IReadOnlyDictionary<string, string[]>? Details { get; }

    public bool Succeeded => Error is null;

    public static AuthResult<T> Ok(T value) => new(value, null, null);

    public static AuthResult<T> Fail(AuthError error, IReadOnlyDictionary<string, string[]>? details = null) =>
        new(default, error, details);
}

/// <summary>What /api/v1/auth/login and /api/v1/auth/login/mfa give back: tokens, or a pending MFA step.</summary>
public sealed record LoginOutcome(IssuedTokens? Tokens, string? MfaToken);

public interface IAuthService
{
    Task<AuthResult<RegisterResponse>> RegisterAsync(RegisterRequest request, ClientInfo client, CancellationToken ct);

    Task<AuthResult<LoginOutcome>> LoginAsync(LoginRequest request, ClientInfo client, CancellationToken ct);

    Task<AuthResult<LoginOutcome>> CompleteMfaLoginAsync(LoginMfaRequest request, ClientInfo client, CancellationToken ct);

    Task<AuthResult<IssuedTokens>> RefreshAsync(string refreshToken, ClientInfo client, CancellationToken ct);

    /// <summary>Revokes one session only. Other devices stay signed in.</summary>
    Task LogoutAsync(Guid sessionId, CancellationToken ct);

    Task<MeResponse?> GetMeAsync(Guid userId, CancellationToken ct);

    /// <summary>Always completes the same way, whether the email exists or not.</summary>
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct);

    Task<AuthResult<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct);

    Task<LegalVersionResponse?> GetCurrentLegalVersionAsync(CancellationToken ct);
}
