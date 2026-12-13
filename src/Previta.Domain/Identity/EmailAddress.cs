using System.Net.Mail;
using Previta.Domain.Common;

namespace Previta.Domain.Identity;

/// <summary>
/// Email normalizado (minúsculas, sem espaços). É o identificador de login, único na plataforma.
/// </summary>
public sealed record EmailAddress
{
    public const int MaxLength = 254;

    private EmailAddress(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<EmailAddress> Create(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant() ?? string.Empty;
        if (normalized.Length is 0 or > MaxLength
            || !MailAddress.TryCreate(normalized, out var parsed)
            || !string.Equals(parsed.Address, normalized, StringComparison.Ordinal))
        {
            return IdentityErrors.EmailInvalid;
        }

        return new EmailAddress(normalized);
    }

    public override string ToString() => Value;
}
