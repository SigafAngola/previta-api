using Previta.Domain.Common;

namespace Previta.Domain.Organization.Companies;

/// <summary>
/// NIF de uma empresa, normalizado (maiúsculas, sem espaços nas pontas). O formato exacto do NIF angolano
/// ainda não foi validado [JUR]: aceita 5 a 20 letras e dígitos.
/// </summary>
public sealed record TaxNumber
{
    public const int MinLength = 5;
    public const int MaxLength = 20;

    private TaxNumber(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<TaxNumber> Create(string? value)
    {
        var normalized = value?.Trim().ToUpperInvariant() ?? string.Empty;
        if (normalized.Length is < MinLength or > MaxLength || !normalized.All(char.IsAsciiLetterOrDigit))
        {
            return CompanyErrors.TaxNumberInvalid;
        }

        return new TaxNumber(normalized);
    }

    public override string ToString() => Value;
}
