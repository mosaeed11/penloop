using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Penloop.Infrastructure.Persistence;

namespace Penloop.Api.Common;

/// <summary>Turns every exception into an ApiResponse. Details of an unexpected one go to the log, never to the client.</summary>
public sealed class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext http)
    {
        try
        {
            await next(http);
        }
        catch (ApiException ex)
        {
            await WriteAsync(http, ex.Status, ex.Message);
        }
        catch (BadHttpRequestException ex)
        {
            await WriteAsync(http, ex.StatusCode, "The request could not be read.");
        }
        catch (OperationCanceledException) when (http.RequestAborted.IsCancellationRequested)
        {
            // the client closed the connection, nobody is waiting for an answer
        }
        catch (Exception ex) when (!http.Response.HasStarted && ex.IsDeadlock())
        {
            logger.LogWarning(ex, "Deadlock on {Method} {Path}", http.Request.Method, http.Request.Path);
            await WriteAsync(http, 409, "Someone else changed this at the same moment. Please try again.");
        }
        catch (Exception ex) when (!http.Response.HasStarted)
        {
            logger.LogError(ex, "Unhandled error on {Method} {Path}", http.Request.Method, http.Request.Path);
            await WriteAsync(http, 500, "Something went wrong. Please try again.");
        }
    }

    public static Task WriteAsync(HttpContext http, int status, string message)
    {
        http.Response.StatusCode = status;
        var json = http.RequestServices.GetRequiredService<IOptions<JsonOptions>>();
        return http.Response.WriteAsJsonAsync(ApiResponse.Fail(message), json.Value.JsonSerializerOptions);
    }

    public static string DefaultMessage(int status) => status switch
    {
        401 => "Please sign in first.",
        403 => "Your role does not allow this.",
        404 => "Not found.",
        405 => "This method is not allowed here.",
        415 => "Send the request as JSON.",
        429 => "Too many requests. Wait a minute and try again.",
        _ => "The request could not be completed."
    };
}
