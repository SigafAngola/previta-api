using Previta.Domain.Common;

namespace Previta.Domain.Organization.Companies;

public enum CompanyStatus
{
    Active,
    Inactive,
}

/// <summary>
/// Empregador cliente, dentro de um tenant (ADR-004). O NIF é único por tenant: a mesma empresa pode existir
/// em dois tenants (dois prestadores) sem partilha de dados.
/// </summary>
public sealed class Company : AggregateRoot, ITenantOwned
{
    public const int NameMaxLength = 200;
    public const int TaxNumberMaxLength = 20;

    private Company(Guid id, Guid tenantId, string name, string taxNumber)
        : base(id)
    {
        TenantId = tenantId;
        Name = name;
        TaxNumber = taxNumber;
        Status = CompanyStatus.Active;
    }

    private Company()
    {
        Name = string.Empty;
        TaxNumber = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; }

    /// <summary>NIF. O formato exacto do NIF angolano ainda não foi validado [JUR]: aceita 5 a 20 letras e dígitos.</summary>
    public string TaxNumber { get; private set; }

    public CompanyStatus Status { get; private set; }

    public static Result<Company> Create(Guid id, Guid tenantId, string? name, string? taxNumber)
    {
        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("O tenant é obrigatório.", nameof(tenantId));
        }

        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > NameMaxLength)
        {
            return CompanyErrors.NameInvalid;
        }

        var nif = taxNumber?.Trim().ToUpperInvariant() ?? string.Empty;
        if (nif.Length is < 5 or > TaxNumberMaxLength || !nif.All(char.IsAsciiLetterOrDigit))
        {
            return CompanyErrors.TaxNumberInvalid;
        }

        return new Company(id, tenantId, trimmed, nif);
    }
}

public static class CompanyErrors
{
    public static readonly Error NameInvalid =
        Error.Validation("ORG.COMPANY.NAME_INVALID", "O nome é obrigatório e tem no máximo 200 caracteres.");

    public static readonly Error TaxNumberInvalid =
        Error.Validation("ORG.COMPANY.TAX_NUMBER_INVALID", "O NIF deve ter entre 5 e 20 letras ou dígitos.");

    public static readonly Error TaxNumberTaken =
        Error.Conflict("ORG.COMPANY.TAX_NUMBER_TAKEN", "Já existe uma empresa com este NIF neste tenant.");

    // 404 também quando existe noutro tenant ou fora do âmbito: não revela a existência (anti-IDOR).
    public static readonly Error NotFound =
        Error.NotFound("ORG.COMPANY.NOT_FOUND", "A empresa não existe.");
}
