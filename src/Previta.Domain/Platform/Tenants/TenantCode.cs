using System.Text.RegularExpressions;
using Previta.Domain.Common;

namespace Previta.Domain.Platform.Tenants;

/// <summary>
/// Código curto e estável do tenant (ex.: "clinica-luanda"): minúsculas, dígitos e hífen, 3 a 63 caracteres.
/// </summary>
public sealed partial record TenantCode
{
    public const int MinLength = 3;
    public const int MaxLength = 63;

    private TenantCode(string value)
    {
        Value = value;
    }

    public string Value { get; }

    public static Result<TenantCode> Create(string? value)
    {
        var normalized = value?.Trim().ToLowerInvariant() ?? string.Empty;

        if (normalized.Length is < MinLength or > MaxLength || !Pattern().IsMatch(normalized))
        {
            return Error.Validation(
                "PLATFORM.TENANT.CODE_INVALID",
                $"O código deve ter entre {MinLength} e {MaxLength} caracteres: letras minúsculas, dígitos e hífen, sem hífen no início ou no fim.");
        }

        return new TenantCode(normalized);
    }

    public override string ToString() => Value;

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Pattern();
}
