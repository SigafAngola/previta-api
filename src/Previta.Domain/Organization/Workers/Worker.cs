using Previta.Domain.Common;

namespace Previta.Domain.Organization.Workers;

public enum WorkerStatus
{
    Active,
    Inactive,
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

    private Worker(Guid id, Guid tenantId, Guid companyId, string fullName, string? documentNumber, string? jobTitle)
        : base(id)
    {
        TenantId = tenantId;
        CompanyId = companyId;
        FullName = fullName;
        DocumentNumber = documentNumber;
        JobTitle = jobTitle;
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

    public WorkerStatus Status { get; private set; }

    public static Result<Worker> Create(Guid id, Guid tenantId, Guid companyId, string? fullName, string? documentNumber, string? jobTitle)
    {
        if (tenantId == Guid.Empty || companyId == Guid.Empty)
        {
            throw new ArgumentException("O tenant e a empresa são obrigatórios.");
        }

        var details = Normalize(fullName, documentNumber, jobTitle);
        if (details.IsFailure)
        {
            return details.Error;
        }

        var (name, document, title) = details.Value;
        var worker = new Worker(id, tenantId, companyId, name, document, title);
        worker.Raise(new WorkerAdmitted(worker.Id, tenantId, companyId));
        return worker;
    }

    public Result Update(string? fullName, string? documentNumber, string? jobTitle)
    {
        var details = Normalize(fullName, documentNumber, jobTitle);
        if (details.IsFailure)
        {
            return Result.Failure(details.Error);
        }

        (FullName, DocumentNumber, JobTitle) = details.Value;
        return Result.Success();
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

    private static Result<(string Name, string? Document, string? Title)> Normalize(string? fullName, string? documentNumber, string? jobTitle)
    {
        var name = fullName?.Trim() ?? string.Empty;
        if (name.Length is 0 or > FullNameMaxLength)
        {
            return WorkerErrors.FullNameInvalid;
        }

        var document = string.IsNullOrWhiteSpace(documentNumber) ? null : documentNumber.Trim().ToUpperInvariant();
        if (document is { Length: > DocumentNumberMaxLength })
        {
            return WorkerErrors.DocumentNumberInvalid;
        }

        var title = string.IsNullOrWhiteSpace(jobTitle) ? null : jobTitle.Trim();
        if (title is { Length: > JobTitleMaxLength })
        {
            return WorkerErrors.JobTitleInvalid;
        }

        return (name, document, title);
    }
}

public static class WorkerErrors
{
    public static readonly Error FullNameInvalid =
        Error.Validation("ORG.WORKER.FULL_NAME_INVALID", "O nome é obrigatório e tem no máximo 200 caracteres.");

    public static readonly Error DocumentNumberInvalid =
        Error.Validation("ORG.WORKER.DOCUMENT_NUMBER_INVALID", "O número do documento tem no máximo 30 caracteres.");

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
