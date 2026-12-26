namespace Penloop.Api.Common;

/// <summary>
/// Adds "message" to every error: one sentence the website and the app can show as it is.
/// For a validation error it is the first field's message, otherwise the title.
/// </summary>
public static class ProblemMessage
{
    public static void Add(ProblemDetailsContext context)
    {
        var problem = context.ProblemDetails;
        var firstFieldError = (problem as HttpValidationProblemDetails)?.Errors.Values.SelectMany(e => e).FirstOrDefault();
        problem.Extensions["message"] = firstFieldError ?? problem.Title;
    }
}
