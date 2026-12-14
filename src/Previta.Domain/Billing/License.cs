using Previta.Domain.Common;

namespace Previta.Domain.Billing;

public enum LicenseTarget
{
    Organization,
    Company,
}

public enum LicenseStatus
{
    Pending,
    Active,
    Rejected,
    Expired,
    Superseded,
}

public static class LicenseCalendar
{
    private static readonly TimeSpan AngolaUtcOffset = TimeSpan.FromHours(1);

    public static DateOnly Today(DateTimeOffset now) =>
        DateOnly.FromDateTime(now.ToOffset(AngolaUtcOffset).DateTime);
}

/// <summary>Pedido de licença e comprovativo de pagamento para uma organização ou empresa.</summary>
public sealed class License : AggregateRoot, ITenantOwned
{
    public const int ProofNameMaxLength = 255;
    public const int RejectionReasonMaxLength = 500;
    public const int ProofExceptionReasonMaxLength = 500;

    private License(
        Guid id,
        Guid tenantId,
        Guid targetId,
        LicenseTarget target,
        string proofName,
        string contentType,
        long proofLength,
        DateTimeOffset submittedAt,
        bool hasProof = true,
        string? proofExceptionReason = null)
        : base(id)
    {
        TenantId = tenantId;
        TargetId = targetId;
        Target = target;
        ProofName = proofName;
        ContentType = contentType;
        ProofLength = proofLength;
        SubmittedAt = submittedAt;
        HasProof = hasProof;
        ProofExceptionReason = proofExceptionReason;
        Status = LicenseStatus.Pending;
    }

    private License()
    {
        ProofName = string.Empty;
        ContentType = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public Guid TargetId { get; private set; }

    public LicenseTarget Target { get; private set; }

    public string ProofName { get; private set; }

    public string ContentType { get; private set; }

    public long ProofLength { get; private set; }

    public bool HasProof { get; private set; }

    public string? ProofExceptionReason { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }

    public LicenseStatus Status { get; private set; }

    public DateOnly? ValidFrom { get; private set; }

    public DateOnly? ValidUntil { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTimeOffset? ReviewedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public static Result<License> Submit(
        Guid id,
        Guid tenantId,
        Guid targetId,
        LicenseTarget target,
        string? proofName,
        string? contentType,
        long proofLength,
        DateTimeOffset submittedAt)
    {
        var name = Path.GetFileName((proofName?.Trim() ?? string.Empty).Replace('\\', '/'));
        if (tenantId == Guid.Empty || targetId == Guid.Empty || !Enum.IsDefined(target)
            || name.Length is 0 or > ProofNameMaxLength
            || contentType is not ("application/pdf" or "image/jpeg" or "image/png")
            || proofLength is <= 0 or > 10 * 1024 * 1024)
        {
            return LicenseErrors.InvalidProof;
        }

        return new License(id, tenantId, targetId, target, name, contentType, proofLength, submittedAt);
    }

    public static Result<License> ActivateWithoutProof(
        Guid id,
        Guid tenantId,
        Guid targetId,
        LicenseTarget target,
        DateOnly validFrom,
        DateOnly validUntil,
        string? reason,
        Guid reviewer,
        DateTimeOffset activatedAt)
    {
        var exceptionReason = reason?.Trim() ?? string.Empty;
        if (id == Guid.Empty || tenantId == Guid.Empty || targetId == Guid.Empty
            || target != LicenseTarget.Company
            || validUntil < validFrom
            || exceptionReason.Length is < 10 or > ProofExceptionReasonMaxLength
            || reviewer == Guid.Empty)
        {
            return LicenseErrors.InvalidProofException;
        }

        var license = new License(
            id,
            tenantId,
            targetId,
            target,
            "Sem comprovativo",
            string.Empty,
            0,
            activatedAt,
            hasProof: false,
            proofExceptionReason: exceptionReason)
        {
            Status = LicenseStatus.Active,
            ValidFrom = validFrom,
            ValidUntil = validUntil,
            ReviewedBy = reviewer,
            ReviewedAt = activatedAt,
        };
        return license;
    }

    /// <summary>
    /// Licença de organização concedida pelo operador no arranque (migrator: organização inicial ou dados de
    /// demonstração). Sem comprovativo. Não está exposta na API: as excepções pedidas por utilizadores são só para empresas.
    /// </summary>
    public static License ForOperatorOrganization(
        Guid id,
        Guid tenantId,
        DateOnly validFrom,
        DateOnly validUntil,
        Guid reviewer,
        DateTimeOffset activatedAt,
        string reason = "Organização inicial do operador (arranque do sistema).") =>
        new(
            id,
            tenantId,
            tenantId,
            LicenseTarget.Organization,
            "Sem comprovativo",
            string.Empty,
            0,
            activatedAt,
            hasProof: false,
            proofExceptionReason: reason)
        {
            Status = LicenseStatus.Active,
            ValidFrom = validFrom,
            ValidUntil = validUntil,
            ReviewedBy = reviewer,
            ReviewedAt = activatedAt,
        };

    public Result Approve(DateOnly validFrom, DateOnly validUntil, Guid reviewer, DateTimeOffset reviewedAt)
    {
        if (Status != LicenseStatus.Pending)
        {
            return Result.Failure(LicenseErrors.NotPending);
        }

        if (reviewer == Guid.Empty || validUntil < validFrom)
        {
            return Result.Failure(LicenseErrors.InvalidPeriod);
        }

        Status = LicenseStatus.Active;
        ValidFrom = validFrom;
        ValidUntil = validUntil;
        ReviewedBy = reviewer;
        ReviewedAt = reviewedAt;
        RejectionReason = null;
        return Result.Success();
    }

    public Result Reject(string? reason, Guid reviewer, DateTimeOffset reviewedAt)
    {
        var trimmedReason = reason?.Trim() ?? string.Empty;
        if (Status != LicenseStatus.Pending)
        {
            return Result.Failure(LicenseErrors.NotPending);
        }

        if (trimmedReason.Length is 0 or > RejectionReasonMaxLength || reviewer == Guid.Empty)
        {
            return Result.Failure(LicenseErrors.InvalidRejection);
        }

        Status = LicenseStatus.Rejected;
        ReviewedBy = reviewer;
        ReviewedAt = reviewedAt;
        RejectionReason = trimmedReason;
        return Result.Success();
    }

    public Result Expire()
    {
        if (Status != LicenseStatus.Active)
        {
            return Result.Failure(LicenseErrors.NotActive);
        }

        Status = LicenseStatus.Expired;
        return Result.Success();
    }

    public void Supersede()
    {
        if (Status == LicenseStatus.Active)
        {
            Status = LicenseStatus.Superseded;
        }
    }
}

public static class LicenseErrors
{
    public static readonly Error InvalidProof =
        Error.Validation("BILLING.PROOF.INVALID", "O comprovativo deve ser PDF, JPEG ou PNG e ter no máximo 10 MiB.");

    public static readonly Error InvalidProofException =
        Error.Validation("BILLING.LICENSE.EXCEPTION_INVALID", "A excepção exige uma empresa, um período válido e um motivo entre 10 e 500 caracteres.");

    public static readonly Error ProofUnavailable =
        Error.Conflict("BILLING.PROOF.NOT_AVAILABLE", "Esta licença foi activada por excepção administrativa e não tem comprovativo para descarregar.");

    public static readonly Error NotFound =
        Error.NotFound("BILLING.LICENSE.NOT_FOUND", "A licença não existe.");

    public static readonly Error PendingExists =
        Error.Conflict("BILLING.LICENSE.PENDING_EXISTS", "Já existe um comprovativo pendente para esta entidade.");

    public static readonly Error ActiveExists =
        Error.Conflict("BILLING.LICENSE.ACTIVE_EXISTS", "A empresa já tem uma licença activa dentro da validade.");

    public static readonly Error ActiveRequired =
        Error.Conflict("BILLING.LICENSE.ACTIVE_REQUIRED", "A entidade precisa de uma licença activa e dentro da validade.");

    public static readonly Error NotPending =
        Error.Conflict("BILLING.LICENSE.NOT_PENDING", "Só é possível decidir um comprovativo pendente.");

    public static readonly Error NotActive =
        Error.Conflict("BILLING.LICENSE.NOT_ACTIVE", "Só é possível expirar uma licença activa.");

    public static readonly Error InvalidPeriod =
        Error.Validation("BILLING.LICENSE.PERIOD_INVALID", "A validade exige uma data final igual ou posterior à inicial.");

    public static readonly Error InvalidRejection =
        Error.Validation("BILLING.LICENSE.REJECTION_INVALID", "Indique um motivo de rejeição com até 500 caracteres.");
}
