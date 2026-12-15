using Previta.Domain.Common;

namespace Previta.Domain.Organization.Workers;

public enum WorkerStatus
{
    Active,
    Inactive,
}

public enum Gender
{
    Male,
    Female,
}

/// <summary>
/// Dados pessoais de um trabalhador. Obrigatórios: nome, BI, género, data de nascimento e morada. Opcionais:
/// função, telefone, email e número de colaborador.
/// </summary>
public sealed record WorkerProfile(
    string? FullName,
    string? DocumentNumber,
    string? JobTitle,
    Gender? Gender,
    DateOnly? BirthDate,
    string? Address,
    string? Phone = null,
    string? Email = null,
    string? EmployeeNumber = null)
{
    public string? FullName { get; } = FullName;
    public string? DocumentNumber { get; } = DocumentNumber;
    public string? JobTitle { get; } = JobTitle;
    public Gender? Gender { get; } = Gender;
    public DateOnly? BirthDate { get; } = BirthDate;
    public string? Address { get; } = Address;
    public string? Phone { get; } = Phone;
    public string? Email { get; } = Email;
    public string? EmployeeNumber { get; } = EmployeeNumber;
}

/// <summary>
/// Trabalhador de uma empresa cliente, acompanhado em saúde ocupacional. Pertence ao tenant e a uma empresa dele.
/// Quantos podem estar activos é limitado pela empresa (<c>Company.MaxWorkers</c>), por isso admitir ou
/// reactivar passa sempre pela empresa, no caso de uso.
/// </summary>
public sealed class Worker : AggregateRoot, ITenantOwned
{
    public const int FullNameMaxLength = 200;
    public const int DocumentNumberMaxLength = 30;
    public const int JobTitleMaxLength = 120;
    public const int AddressMaxLength = 250;
    public const int PhoneMaxLength = 30;
    public const int EmailMaxLength = 254;
    public const int EmployeeNumberMaxLength = 30;

    /// <summary>Idade mínima para trabalhar (Lei Geral do Trabalho de Angola) e máxima aceite, para apanhar datas trocadas.</summary>
    public const int MinimumAge = 14;
    public const int MaximumAge = 100;

    private Worker(Guid id, Guid tenantId, Guid companyId)
        : base(id)
    {
        TenantId = tenantId;
        CompanyId = companyId;
        FullName = string.Empty;
        Status = WorkerStatus.Active;
    }

    private Worker()
    {
        FullName = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public Guid CompanyId { get; private set; }

    public string FullName { get; private set; }

    /// <summary>Número do documento de identificação (BI ou passaporte). Opcional.</summary>
    public string? DocumentNumber { get; private set; }

    public string? JobTitle { get; private set; }

    /// <summary>Género, data de nascimento e morada: obrigatórios nos registos novos; nulos só em registos antigos.</summary>
    public Gender? Gender { get; private set; }

    public DateOnly? BirthDate { get; private set; }

    public string? Address { get; private set; }

    public string? Phone { get; private set; }

    public string? Email { get; private set; }

    /// <summary>Número interno do colaborador na empresa (opcional, único na empresa).</summary>
    public string? EmployeeNumber { get; private set; }

    public WorkerStatus Status { get; private set; }

    /// <param name="today">Data de referência para validar a idade.</param>
    public static Result<Worker> Create(Guid id, Guid tenantId, Guid companyId, WorkerProfile profile, DateOnly today)
    {
        if (tenantId == Guid.Empty || companyId == Guid.Empty)
        {
            throw new ArgumentException("O tenant e a empresa são obrigatórios.");
        }

        var worker = new Worker(id, tenantId, companyId);
        var applied = worker.Update(profile, today);
        if (applied.IsFailure)
        {
            return applied.Error;
        }

        worker.Raise(new WorkerAdmitted(worker.Id, tenantId, companyId));
        return worker;
    }

    public Result Update(WorkerProfile profile, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var name = profile.FullName?.Trim() ?? string.Empty;
        if (name.Length is 0 or > FullNameMaxLength)
        {
            return Result.Failure(WorkerErrors.FullNameInvalid);
        }

        var document = profile.DocumentNumber?.Trim().ToUpperInvariant() ?? string.Empty;
        if (document.Length is 0 or > DocumentNumberMaxLength)
        {
            return Result.Failure(WorkerErrors.DocumentNumberInvalid);
        }

        var title = Optional(profile.JobTitle);
        if (title is { Length: > JobTitleMaxLength })
        {
            return Result.Failure(WorkerErrors.JobTitleInvalid);
        }

        if (profile.Gender is not { } gender || !Enum.IsDefined(gender))
        {
            return Result.Failure(WorkerErrors.GenderInvalid);
        }

        if (profile.BirthDate is not { } birthDate || AgeOn(birthDate, today) is < MinimumAge or > MaximumAge)
        {
            return Result.Failure(WorkerErrors.BirthDateInvalid);
        }

        var address = Optional(profile.Address);
        if (address is null or { Length: > AddressMaxLength })
        {
            return Result.Failure(WorkerErrors.AddressInvalid);
        }

        var phone = Optional(profile.Phone);
        if (phone is not null && (phone.Length > PhoneMaxLength || !phone.All(c => char.IsAsciiDigit(c) || c is '+' or ' ' or '-' or '(' or ')')))
        {
            return Result.Failure(WorkerErrors.PhoneInvalid);
        }

        var email = Optional(profile.Email)?.ToLowerInvariant();
        if (email is not null && (email.Length > EmailMaxLength || !LooksLikeEmail(email)))
        {
            return Result.Failure(WorkerErrors.EmailInvalid);
        }

        var employeeNumber = Optional(profile.EmployeeNumber)?.ToUpperInvariant();
        if (employeeNumber is { Length: > EmployeeNumberMaxLength })
        {
            return Result.Failure(WorkerErrors.EmployeeNumberInvalid);
        }

        FullName = name;
        DocumentNumber = document;
        JobTitle = title;
        Gender = gender;
        BirthDate = birthDate;
        Address = address;
        Phone = phone;
        Email = email;
        EmployeeNumber = employeeNumber;
        return Result.Success();
    }

    /// <summary>Idade em anos completos na data indicada.</summary>
    public static int AgeOn(DateOnly birthDate, DateOnly today)
    {
        var age = today.Year - birthDate.Year;
        return birthDate > today.AddYears(-age) ? age - 1 : age;
    }

    /// <summary>Deixa de estar activo (saiu da empresa). Nunca apaga o histórico.</summary>
    public Result Deactivate()
    {
        if (Status == WorkerStatus.Inactive)
        {
            return Result.Failure(WorkerErrors.AlreadyInactive);
        }

        Status = WorkerStatus.Inactive;
        Raise(new WorkerDeactivated(Id, TenantId, CompanyId));
        return Result.Success();
    }

    public Result Activate()
    {
        if (Status == WorkerStatus.Active)
        {
            return Result.Failure(WorkerErrors.AlreadyActive);
        }

        Status = WorkerStatus.Active;
        Raise(new WorkerActivated(Id, TenantId, CompanyId));
        return Result.Success();
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static bool LooksLikeEmail(string value)
    {
        var at = value.IndexOf('@', StringComparison.Ordinal);
        return at > 0
            && at == value.LastIndexOf('@')
            && value.IndexOf('.', at) > at + 1
            && !value.EndsWith('.')
            && !value.Any(char.IsWhiteSpace);
    }
}

public static class WorkerErrors
{
    public static readonly Error FullNameInvalid =
        Error.Validation("ORG.WORKER.FULL_NAME_INVALID", "O nome é obrigatório e tem no máximo 200 caracteres.");

    public static readonly Error DocumentNumberInvalid =
        Error.Validation("ORG.WORKER.DOCUMENT_NUMBER_INVALID", "O número do BI é obrigatório e tem no máximo 30 caracteres.");

    public static readonly Error GenderInvalid =
        Error.Validation("ORG.WORKER.GENDER_INVALID", "Indique o género: Male (masculino) ou Female (feminino).");

    public static readonly Error BirthDateInvalid =
        Error.Validation("ORG.WORKER.BIRTH_DATE_INVALID", "A data de nascimento é obrigatória e o trabalhador tem de ter entre 14 e 100 anos.");

    public static readonly Error AddressInvalid =
        Error.Validation("ORG.WORKER.ADDRESS_INVALID", "A morada é obrigatória e tem no máximo 250 caracteres.");

    public static readonly Error PhoneInvalid =
        Error.Validation("ORG.WORKER.PHONE_INVALID", "Telefone inválido: só algarismos, espaços, +, - e parênteses (até 30).");

    public static readonly Error EmailInvalid =
        Error.Validation("ORG.WORKER.EMAIL_INVALID", "Email inválido.");

    public static readonly Error EmployeeNumberInvalid =
        Error.Validation("ORG.WORKER.EMPLOYEE_NUMBER_INVALID", "O número de colaborador tem no máximo 30 caracteres.");

    public static readonly Error EmployeeNumberTaken =
        Error.Conflict("ORG.WORKER.EMPLOYEE_NUMBER_TAKEN", "Já existe um colaborador com este número na empresa.");

    public static readonly Error JobTitleInvalid =
        Error.Validation("ORG.WORKER.JOB_TITLE_INVALID", "A função tem no máximo 120 caracteres.");

    public static readonly Error DocumentNumberTaken =
        Error.Conflict("ORG.WORKER.DOCUMENT_NUMBER_TAKEN", "Já existe um trabalhador com este número de documento na organização.");

    public static readonly Error AlreadyActive =
        Error.Conflict("ORG.WORKER.ALREADY_ACTIVE", "O trabalhador já está activo.");

    public static readonly Error AlreadyInactive =
        Error.Conflict("ORG.WORKER.ALREADY_INACTIVE", "O trabalhador já está inactivo.");

    // 404 também noutro tenant ou fora do âmbito de empresas: não revela a existência (anti-IDOR).
    public static readonly Error NotFound =
        Error.NotFound("ORG.WORKER.NOT_FOUND", "O trabalhador não existe.");
}
