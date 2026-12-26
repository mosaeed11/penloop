using Penloop.Infrastructure.Common;

namespace Penloop.Api.Common;

/// <summary>
/// One place that turns service results into HTTP answers, so every endpoint uses the same status
/// codes and the same ProblemDetails shape, with a stable "code" the frontend can switch on.
/// </summary>
public static class ResultHttpExtensions
{
    public static IResult ToOk<T>(this Result<T> result) =>
        result.Succeeded ? Results.Ok(result.Value) : result.Error!.ToProblem();

    public static IResult ToCreated<T>(this Result<T> result, Func<T, string> location) =>
        result.Succeeded ? Results.Created(location(result.Value!), result.Value) : result.Error!.ToProblem();

    public static IResult ToNoContent(this Result result) =>
        result.Succeeded ? Results.NoContent() : result.Error!.ToProblem();

    public static IResult ToNoContent<T>(this Result<T> result) =>
        result.Succeeded ? Results.NoContent() : result.Error!.ToProblem();

    public static IResult ToProblem(this Error error)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = error.Code };

        if (error.Kind == ErrorKind.Validation && error.Fields is not null)
        {
            return Results.ValidationProblem(
                error.Fields.ToDictionary(f => f.Key, f => f.Value),
                title: error.Message,
                extensions: extensions);
        }

        var status = error.Kind switch
        {
            ErrorKind.Validation => StatusCodes.Status400BadRequest,
            ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
            ErrorKind.NotFound => StatusCodes.Status404NotFound,
            ErrorKind.Conflict => StatusCodes.Status409Conflict,
            ErrorKind.TooManyRequests => StatusCodes.Status429TooManyRequests,
            _ => StatusCodes.Status400BadRequest
        };

        return Results.Problem(statusCode: status, title: error.Message, extensions: extensions);
    }
}
