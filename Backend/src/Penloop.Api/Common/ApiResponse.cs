namespace Penloop.Api.Common;

/// <summary>The one shape of every JSON answer, so Mobile and Website read them all the same way.</summary>
/// <param name="Message">One sentence that can be shown to the user as it is.</param>
/// <param name="Errors">Field name to its messages, only when the input was not valid.</param>
public sealed record ApiResponse<T>(bool Success, T? Data, string? Message = null, IDictionary<string, string[]>? Errors = null);

public static class ApiResponse
{
    public static ApiResponse<T> Ok<T>(T data, string? message = null) => new(true, data, message);

    public static ApiResponse<object> Done(string message) => new(true, null, message);

    public static ApiResponse<object> Fail(string message, IDictionary<string, string[]>? errors = null) => new(false, null, message, errors);
}
