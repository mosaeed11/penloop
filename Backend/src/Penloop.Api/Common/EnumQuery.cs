namespace Penloop.Api.Common;

/// <summary>
/// An enum in the query string, written the way the JSON writes it ("in_review", "open").
/// Minimal APIs bind enums with a case-sensitive Enum.TryParse, which would refuse the snake_case
/// values the API returns; an unknown value is still a 400.
/// </summary>
public readonly record struct EnumQuery<T>(T Value) where T : struct, Enum
{
    public static bool TryParse(string? text, out EnumQuery<T> result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(text) || char.IsDigit(text.Trim()[0]))
        {
            return false; // numbers are refused, as in the JSON
        }
        if (!Enum.TryParse<T>(text.Replace("_", "").Trim(), ignoreCase: true, out var value) || !Enum.IsDefined(value))
        {
            return false;
        }
        result = new EnumQuery<T>(value);
        return true;
    }
}
