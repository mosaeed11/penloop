using System.Net.Mail;
using FluentValidation;

namespace DnC.Application.Common;

public static class EmailRule
{
    /// <summary>
    /// For an address we are about to store and write to. FluentValidation's EmailAddress() only looks for one @
    /// in the middle, so "a b@example.com" passes it and then no mail server takes it.
    /// </summary>
    public static IRuleBuilderOptions<T, string> DeliverableEmail<T>(this IRuleBuilder<T, string> rule) =>
        rule.EmailAddress().Must(IsDeliverable).WithMessage("'{PropertyName}' is not a valid email address.");

    // MailAddress also reads "Name name@example.com"; comparing leaves only a bare address
    private static bool IsDeliverable(string? email) =>
        email is null || (MailAddress.TryCreate(email.Trim(), out var parsed) && parsed.Address == email.Trim());
}
