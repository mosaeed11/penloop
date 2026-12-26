namespace Penloop.Infrastructure.Common;

/// <summary>What kind of failure; the API turns each into one HTTP status.</summary>
public enum ErrorKind
{
    Validation,   // 400
    Forbidden,    // 403
    NotFound,     // 404
    Conflict,     // 409
    TooManyRequests // 429
}

/// <summary>
/// A failure the caller can act on. <see cref="Code"/> is stable (snake_case) so the React app can
/// switch on it; <see cref="Message"/> is for people.
/// </summary>
public sealed record Error(ErrorKind Kind, string Code, string Message, IReadOnlyDictionary<string, string[]>? Fields = null)
{
    public static Error NotFound(string what) => new(ErrorKind.NotFound, "not_found", $"{what} was not found.");

    public static Error Validation(string field, string message) =>
        new(ErrorKind.Validation, "validation_failed", message, new Dictionary<string, string[]> { [field] = [message] });

    public static Error Conflict(string code, string message) => new(ErrorKind.Conflict, code, message);

    public static Error Forbidden(string code, string message) => new(ErrorKind.Forbidden, code, message);
}

public sealed class Result<T>
{
    private Result(T? value, Error? error)
    {
        Value = value;
        Error = error;
    }

    public T? Value { get; }
    public Error? Error { get; }
    public bool Succeeded => Error is null;

    public static Result<T> Ok(T value) => new(value, null);

    public static Result<T> Fail(Error error) => new(default, error);

    public static implicit operator Result<T>(T value) => Ok(value);

    public static implicit operator Result<T>(Error error) => Fail(error);
}

/// <summary>For actions with nothing to return.</summary>
public sealed class Result
{
    public static readonly Result Success = new(null);

    private Result(Error? error) => Error = error;

    public Error? Error { get; }
    public bool Succeeded => Error is null;

    public static implicit operator Result(Error error) => new(error);
}
