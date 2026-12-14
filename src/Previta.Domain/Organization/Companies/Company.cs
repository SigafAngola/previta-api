using Previta.Domain.Common;
using Previta.Domain.Identity;

namespace Previta.Domain.Organization.Companies;

public enum CompanyStatus
{
    Active,
    Inactive,
}

/// <summary>Dados pedidos no registo de uma empresa cliente.</summary>
public sealed class CompanyRegistration(string? name, string? taxNumber, string? email, string? phone, string? address, string? contactName)
{
    public string? Name { get; } = name;

    public string? TaxNumber { get; } = taxNumber;

    public string? Email { get; } = email;

    public string? Phone { get; } = phone;

    public string? Address { get; } = address;

    public string? ContactName { get; } = contactName;
}

/// <summary>
/// Empregador cliente, dentro de um tenant (ADR-004). O NIF é único por tenant: a mesma empresa pode existir
/// em dois tenants (dois prestadores) sem partilha de dados. A empresa paga a adesão anual ao sistema; o limite
/// de colaboradores contratado e as cobranças vivem na sua subscrição (ADR-017). O administrador pode ainda
/// fixar um máximo de trabalhadores activos (<see cref="MaxWorkers"/>), controlado aqui a cada admissão.
/// </summary>
public sealed class Company : AggregateRoot, ITenantOwned
{
    public const int NameMaxLength = 200;
    public const int TaxNumberMaxLength = Companies.TaxNumber.MaxLength;
    public const int PhoneMaxLength = 30;
    public const int AddressMaxLength = 300;
    public const int ContactNameMaxLength = 150;
    public const int MaxWorkerLimit = 1_000_000;

    private Company(Guid id, Guid tenantId, string name, TaxNumber taxNumber)
        : base(id)
    {
        TenantId = tenantId;
        Name = name;
        TaxNumber = taxNumber;
        Status = CompanyStatus.Inactive;
        Email = string.Empty;
        Phone = string.Empty;
        Address = string.Empty;
        ContactName = string.Empty;
    }

    private Company()
    {
        Name = string.Empty;
        TaxNumber = null!;
        Email = string.Empty;
        Phone = string.Empty;
        Address = string.Empty;
        ContactName = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; }

    public TaxNumber TaxNumber { get; private set; }

    /// <summary>Email de contacto da empresa (recebe o email de boas-vindas).</summary>
    public string Email { get; private set; }

    public string Phone { get; private set; }

    public string Address { get; private set; }

    /// <summary>Pessoa responsável pela empresa no contrato.</summary>
    public string ContactName { get; private set; }

    public bool HasLogo { get; private set; }

    public CompanyStatus Status { get; private set; }

    /// <summary>Máximo de trabalhadores activos, definido pelo administrador. Nulo = sem limite.</summary>
    public int? MaxWorkers { get; private set; }

    /// <summary>
    /// Trabalhadores activos, mantido pelo agregado. Cada admissão ou saída altera a empresa e por isso a sua
    /// versão: dois pedidos em simultâneo para a última vaga não passam os dois (concorrência optimista).
    /// </summary>
    public int ActiveWorkers { get; private set; }

    /// <summary>
    /// Criação mínima (nome e NIF). A empresa fica inactiva até a licença ser aprovada (ou o administrador a activar).
    /// </summary>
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

        var nif = Companies.TaxNumber.Create(taxNumber);
        if (nif.IsFailure)
        {
            return nif.Error;
        }

        var company = new Company(id, tenantId, trimmed, nif.Value);
        company.Raise(new CompanyRegistered(company.Id, tenantId));
        return company;
    }

    /// <summary>
    /// Registo completo: nome, NIF, email, telefone, morada e responsável. O logotipo é guardado à parte.
    /// A adesão (subscrição) é criada no mesmo registo; a empresa fica inactiva até a licença ser aprovada
    /// (comprovativo de pagamento ou excepção do administrador).
    /// </summary>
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
        company.Status = CompanyStatus.Inactive;
        return company;
    }

    public void MarkLogoUploaded() => HasLogo = true;

    /// <summary>Muda o nome. O NIF identifica a empresa no tenant e não muda.</summary>
    public Result Rename(string? name)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > NameMaxLength)
        {
            return Result.Failure(CompanyErrors.NameInvalid);
        }

        Name = trimmed;
        return Result.Success();
    }

    /// <summary>Desactiva a empresa (deixa de ser cliente). Nunca apaga dados.</summary>
    public Result Deactivate()
    {
        if (Status == CompanyStatus.Inactive)
        {
            return Result.Failure(CompanyErrors.AlreadyInactive);
        }

        Status = CompanyStatus.Inactive;
        Raise(new CompanyDeactivated(Id, TenantId));
        return Result.Success();
    }

    /// <summary>Define o máximo de trabalhadores activos (nulo = sem limite). Não pode ficar abaixo dos actuais.</summary>
    public Result SetWorkerLimit(int? maxWorkers)
    {
        if (maxWorkers is < 0 or > MaxWorkerLimit)
        {
            return Result.Failure(CompanyErrors.WorkerLimitInvalid);
        }

        if (maxWorkers < ActiveWorkers)
        {
            return Result.Failure(CompanyErrors.WorkerLimitBelowActive);
        }

        MaxWorkers = maxWorkers;
        return Result.Success();
    }

    /// <summary>Ocupa uma vaga para um trabalhador activo: a empresa tem de estar activa e abaixo do limite.</summary>
    public Result AdmitWorker()
    {
        if (Status != CompanyStatus.Active)
        {
            return Result.Failure(CompanyErrors.Inactive);
        }

        if (MaxWorkers is { } max && ActiveWorkers >= max)
        {
            return Result.Failure(CompanyErrors.WorkerLimitReached);
        }

        ActiveWorkers++;
        return Result.Success();
    }

    /// <summary>Liberta a vaga de um trabalhador que deixou de estar activo.</summary>
    public void ReleaseWorker()
    {
        if (ActiveWorkers > 0)
        {
            ActiveWorkers--;
        }
    }

    public Result Activate()
    {
        if (Status == CompanyStatus.Active)
        {
            return Result.Failure(CompanyErrors.AlreadyActive);
        }

        Status = CompanyStatus.Active;
        Raise(new CompanyActivated(Id, TenantId));
        return Result.Success();
    }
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

    public static readonly Error AlreadyActive =
        Error.Conflict("ORG.COMPANY.ALREADY_ACTIVE", "A empresa já está activa.");

    public static readonly Error AlreadyInactive =
        Error.Conflict("ORG.COMPANY.ALREADY_INACTIVE", "A empresa já está inactiva.");

    public static readonly Error Inactive =
        Error.Conflict("ORG.COMPANY.INACTIVE", "A empresa está inactiva: reactive-a antes de admitir trabalhadores.");

    public static readonly Error WorkerLimitInvalid =
        Error.Validation("ORG.COMPANY.WORKER_LIMIT_INVALID", "O limite de trabalhadores tem de ser um número entre 0 e 1 000 000, ou vazio para sem limite.");

    public static readonly Error WorkerLimitBelowActive =
        Error.Unprocessable("ORG.COMPANY.WORKER_LIMIT_BELOW_ACTIVE", "O limite não pode ser inferior ao número de trabalhadores activos. Desactive trabalhadores primeiro.");

    public static readonly Error WorkerLimitReached =
        Error.Unprocessable("ORG.COMPANY.WORKER_LIMIT_REACHED", "A empresa atingiu o limite de trabalhadores activos. Peça ao administrador para o aumentar.");

    // 404 também quando existe noutro tenant ou fora do âmbito: não revela a existência (anti-IDOR).
    public static readonly Error NotFound =
        Error.NotFound("ORG.COMPANY.NOT_FOUND", "A empresa não existe.");
}
