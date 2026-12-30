using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Penloop.Api.Common;

public static class ValidationErrors
{
    /// <summary>The 400 answer when the [Required], [StringLength]... attributes on a request are not met.</summary>
    public static IActionResult ToResponse(ActionContext context)
    {
        var errors = context.ModelState
            .Where(entry => entry.Value!.Errors.Count > 0)
            .GroupBy(entry => FieldName(entry.Key))
            .ToDictionary(g => g.Key, g => g.SelectMany(entry => entry.Value!.Errors.Select(e => Message(entry.Key, e.ErrorMessage))).Distinct().ToArray());

        // When the JSON itself can't be read, MVC also says that the whole body is missing. That one only confuses.
        if (errors.Count > 1)
        {
            errors.Remove("request");
        }

        return new BadRequestObjectResult(ApiResponse.Fail(errors.Values.First()[0], errors));
    }

    private static string FieldName(string key) =>
        string.Join('.', key.TrimStart('$', '.').Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName)) is { Length: > 0 } name ? name : "body";

    // Errors from the JSON reader name our C# types, which the client must not see.
    private static string Message(string key, string message) =>
        key.StartsWith('$') || key.Length == 0 || message.Contains("JSON", StringComparison.Ordinal) ? "This value is not valid." : message;
}
