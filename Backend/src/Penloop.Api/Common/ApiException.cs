namespace Penloop.Api.Common;

/// <summary>A request that can't be done, with the HTTP status and a message for the user. ExceptionMiddleware turns it into an ApiResponse.</summary>
public sealed class ApiException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;

    public static ApiException BadRequest(string message) => new(400, message);
    public static ApiException Unauthorized(string message) => new(401, message);
    public static ApiException Forbidden(string message) => new(403, message);
    public static ApiException NotFound(string what) => new(404, $"{what} was not found.");
    public static ApiException Conflict(string message) => new(409, message);
    public static ApiException TooMany(string message) => new(429, message);
}
