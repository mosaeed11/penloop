namespace Penloop.Domain.Common;

/// <summary>
/// A business rule was broken, for example finishing a scan that was never started.
/// Services check the rules first and return a clear error; this is the last line of defence,
/// and the API turns it into 409 Conflict with the same <see cref="Code"/>.
/// </summary>
public sealed class DomainRuleException(string code, string message) : InvalidOperationException(message)
{
    public string Code { get; } = code;
}
