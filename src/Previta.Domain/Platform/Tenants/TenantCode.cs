using System.Text;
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

    /// <summary>
    /// Código gerado a partir do nome no registo público (ex.: "Clínica Luanda" → "clinica-luanda-7k2f").
    /// O sufixo aleatório evita colisões e que o código revele que outra organização com o mesmo nome existe.
    /// </summary>
    public static TenantCode FromName(string? name, string suffix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(suffix);

        // Tabela explícita: a API corre com InvariantGlobalization, onde Normalize(FormD) não decompõe acentos.
        var source = name ?? string.Empty;
        var slug = new StringBuilder(source.Length);
        foreach (var raw in source)
        {
            var c = char.ToLowerInvariant(raw);
            var folded = AccentedLetters.IndexOf(c, StringComparison.Ordinal);
            if (folded >= 0)
            {
                c = PlainLetters[folded];
            }

            slug.Append(char.IsAsciiLetterOrDigit(c) ? c : '-');
        }

        var basePart = Collapse().Replace(slug.ToString(), "-").Trim('-');
        var maxBase = MaxLength - suffix.Length - 1;
        if (basePart.Length > maxBase)
        {
            basePart = basePart[..maxBase].TrimEnd('-');
        }

        var code = basePart.Length == 0 ? $"org-{suffix}" : $"{basePart}-{suffix}";
        return Create(code).Value;
    }

    public override string ToString() => Value;

    private const string AccentedLetters = "áàâãäåéèêëíìîïóòôõöúùûüçñý";
    private const string PlainLetters = "aaaaaaeeeeiiiiooooouuuucny";

    [GeneratedRegex("-{2,}", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Collapse();

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex Pattern();
}
