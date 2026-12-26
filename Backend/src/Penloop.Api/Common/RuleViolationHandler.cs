using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Penloop.Domain.Common;

namespace Penloop.Api.Common;

/// <summary>
/// Two exceptions that mean "your request clashed with the current state", not "the server broke":
/// a broken business rule, and someone else saving the same row first. Both answer 409.
/// Everything else falls through to the default handler (500, no details leaked).
/// </summary>
public sealed class RuleViolationHandler(IProblemDetailsService problems, ILogger<RuleViolationHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is BadHttpRequestException bad)
        {
            // a query value or body that could not be read: the client's mistake, not a 500
            http.Response.StatusCode = bad.StatusCode;
            return await problems.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = http,
                Exception = exception,
                ProblemDetails = { Status = bad.StatusCode, Title = "The request could not be read.", Extensions = { ["code"] = "bad_request" } }
            });
        }

        (string Code, string Title)? conflict = exception switch
        {
            DomainRuleException rule => (rule.Code, rule.Message),
            DbUpdateConcurrencyException => ("concurrent_update", "Someone else changed this at the same moment. Reload and try again."),
            _ => null
        };

        if (conflict is null)
        {
            return false;
        }

        logger.LogInformation("Request refused with 409 {Code}: {Message}", conflict.Value.Code, exception.Message);

        http.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            Exception = exception,
            ProblemDetails =
            {
                Status = StatusCodes.Status409Conflict,
                Title = conflict.Value.Title,
                Extensions = { ["code"] = conflict.Value.Code }
            }
        });
    }
}
