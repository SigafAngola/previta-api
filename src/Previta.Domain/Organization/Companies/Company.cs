using Previta.Domain.Common;
using Previta.Domain.Identity;

namespace Previta.Domain.Organization.Companies;

public enum CompanyStatus
{
    Active,
    Inactive,
}

/// <summary>Dados pedidos no registo de uma empresa cliente.</summary>
public sealed record CompanyRegistration(
    string? Name,
    string? TaxNumber,
    string? Email,
    string? Phone,
    string? Address,
    string? ContactName);

/// <summary>
/// Empregador cliente, dentro de um tenant (ADR-004). O NIF é único por tenant: a mesma empresa pode existir
/// em dois tenants (dois prestadores) sem partilha de dados. A empresa paga a adesão anual ao sistema; o limite
/// de colaboradores e as cobranças vivem na sua subscrição (schema platform, ADR-017).
/// </summary>
public sealed class Company : AggregateRoot, ITenantOwned
{
    public const int NameMaxLength = 200;
    public const int TaxNumberMaxLength = 20;
    public const int PhoneMaxLength = 30;
    public const int AddressMaxLength = 300;
    public const int ContactNameMaxLength = 150;

    private Company(Guid id, Guid tenantId, string name, string taxNumber)
        : base(id)
    {
        TenantId = tenantId;
        Name = name;
        TaxNumber = taxNumber;
        Status = CompanyStatus.Active;
        Email = string.Empty;
        Phone = string.Empty;
        Address = string.Empty;
        ContactName = string.Empty;
    }

    private Company()
    {
        Name = string.Empty;
        TaxNumber = string.Empty;
        Email = string.Empty;
        Phone = string.Empty;
        Address = string.Empty;
        ContactName = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; }

    /// <summary>NIF. O formato exacto do NIF angolano ainda não foi validado [JUR]: aceita 5 a 20 letras e dígitos.</summary>
    public string TaxNumber { get; private set; }

    /// <summary>Email de contacto: recebe o email de boas-vindas e os avisos de cobrança.</summary>
    public string Email { get; private set; }

    public string Phone { get; private set; }

    public string Address { get; private set; }

    /// <summary>Pessoa responsável pela empresa no contrato.</summary>
    public string ContactName { get; private set; }

    public bool HasLogo { get; private set; }

    public CompanyStatus Status { get; private set; }

    /// <summary>Criação mínima (nome e NIF), usada em testes e importações internas.</summary>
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

    /// <summary>Registo completo: nome, NIF, email, telefone, morada e responsável. O logotipo é guardado à parte.</summary>
    public static Result<Company> Register(Guid id, Guid tenantId, CompanyRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);

        var created = Create(id, tenantId, registration.Name, registration.TaxNumber);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var email = EmailAddress.Create(registration.Email);
        if (email.IsFailure)
        {
            return CompanyErrors.EmailInvalid;
        }

        var phone = registration.Phone?.Trim() ?? string.Empty;
        if (phone.Length is 0 or > PhoneMaxLength || !phone.All(c => char.IsAsciiDigit(c) || c is '+' or ' ' or '-' or '(' or ')'))
        {
            return CompanyErrors.PhoneInvalid;
        }

        var address = registration.Address?.Trim() ?? string.Empty;
        if (address.Length > AddressMaxLength)
        {
            return CompanyErrors.AddressInvalid;
        }

        var contact = registration.ContactName?.Trim() ?? string.Empty;
        if (contact.Length > ContactNameMaxLength)
        {
            return CompanyErrors.ContactNameInvalid;
        }

        var company = created.Value;
        company.Email = email.Value.Value;
        company.Phone = phone;
        company.Address = address;
        company.ContactName = contact;
        return company;
    }

    public void MarkLogoUploaded() => HasLogo = true;
}

public static class CompanyErrors
{
    public static readonly Error NameInvalid =
        Error.Validation("ORG.COMPANY.NAME_INVALID", "O nome é obrigatório e tem no máximo 200 caracteres.");

    public static readonly Error TaxNumberInvalid =
        Error.Validation("ORG.COMPANY.TAX_NUMBER_INVALID", "O NIF deve ter entre 5 e 20 letras ou dígitos.");

    public static readonly Error EmailInvalid =
        Error.Validation("ORG.COMPANY.EMAIL_INVALID", "O email de contacto é inválido.");

    public static readonly Error PhoneInvalid =
        Error.Validation("ORG.COMPANY.PHONE_INVALID", "O telefone é obrigatório e só aceita dígitos, espaços, +, - e parênteses (máx. 30).");

    public static readonly Error AddressInvalid =
        Error.Validation("ORG.COMPANY.ADDRESS_INVALID", "A morada tem no máximo 300 caracteres.");

    public static readonly Error ContactNameInvalid =
        Error.Validation("ORG.COMPANY.CONTACT_NAME_INVALID", "O nome do responsável tem no máximo 150 caracteres.");

    public static readonly Error LogoRequired =
        Error.Validation("ORG.COMPANY.LOGO_REQUIRED", "O logotipo da empresa é obrigatório.");

    public static readonly Error LogoInvalid =
        Error.Validation("ORG.COMPANY.LOGO_INVALID", "O logotipo tem de ser PNG, JPEG ou WebP com no máximo 1 MB.");

    public static readonly Error LogoNotFound =
        Error.NotFound("ORG.COMPANY.LOGO_NOT_FOUND", "A empresa não tem logotipo.");

    public static readonly Error TaxNumberTaken =
        Error.Conflict("ORG.COMPANY.TAX_NUMBER_TAKEN", "Já existe uma empresa com este NIF neste tenant.");

    // 404 também quando existe noutro tenant ou fora do âmbito: não revela a existência (anti-IDOR).
    public static readonly Error NotFound =
        Error.NotFound("ORG.COMPANY.NOT_FOUND", "A empresa não existe.");
}
