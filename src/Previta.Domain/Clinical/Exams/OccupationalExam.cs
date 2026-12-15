using Previta.Domain.Clinical.ExamTypes;
using Previta.Domain.Common;

namespace Previta.Domain.Clinical.Exams;

/// <summary>
/// Exame de medicina do trabalho de um trabalhador: pedido, agendamento, exames complementares com resultados e,
/// no fim, a ficha de aptidão emitida pelo médico. Os resultados e as notas clínicas são dados de saúde e só
/// os papéis clínicos os vêem; a entidade empregadora vê a aptidão, as restrições e a validade.
/// </summary>
public sealed class OccupationalExam : AggregateRoot, ITenantOwned
{
    public const int MaxItems = 30;
    public const int ClinicalNotesMaxLength = 4000;
    public const int RestrictionsMaxLength = 1000;
    public const int RecommendationsMaxLength = 1000;
    public const int CancellationReasonMaxLength = 500;

    private readonly List<ExamItem> _items = [];

    private OccupationalExam(Guid id, Guid tenantId, Guid companyId, Guid workerId, ExamKind kind, Guid requestedBy, DateTimeOffset? scheduledFor, DateTimeOffset now)
        : base(id)
    {
        TenantId = tenantId;
        CompanyId = companyId;
        WorkerId = workerId;
        Kind = kind;
        RequestedBy = requestedBy;
        ScheduledFor = scheduledFor;
        Status = scheduledFor is null ? ExamStatus.Requested : ExamStatus.Scheduled;
        ActivityAt = now;
    }

    private OccupationalExam()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid CompanyId { get; private set; }

    public Guid WorkerId { get; private set; }

    public ExamKind Kind { get; private set; }

    public ExamStatus Status { get; private set; }

    public Guid RequestedBy { get; private set; }

    public DateTimeOffset? ScheduledFor { get; private set; }

    public IReadOnlyList<ExamItem> Items => _items;

    /// <summary>Anamnese e achados do exame clínico. Dado clínico.</summary>
    public string? ClinicalNotes { get; private set; }

    public Aptitude? Aptitude { get; private set; }

    public string? Restrictions { get; private set; }

    public string? Recommendations { get; private set; }

    /// <summary>Até quando a aptidão vale (data do próximo exame periódico).</summary>
    public DateOnly? ValidUntil { get; private set; }

    public Guid? ExaminedBy { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? CancellationReason { get; private set; }

    /// <summary>
    /// Última alteração ao exame ou aos seus exames complementares. Muda em cada operação, para a versão do
    /// agregado subir também quando só mudam os itens (concorrência optimista).
    /// </summary>
    public DateTimeOffset ActivityAt { get; private set; }

    public bool IsOpen => Status is ExamStatus.Requested or ExamStatus.Scheduled;

    /// <summary>
    /// Exame fora da data, que passa ao histórico como inactivo: fica intacto, só de consulta, e não conta como actual.
    /// É o concluído com a aptidão vencida (vale até ao fim do dia de <see cref="ValidUntil"/>) e o marcado cuja data
    /// (dia, em UTC) já passou sem ter sido concluído. No próprio dia marcado ainda pode ser realizado.
    /// </summary>
    public bool IsExpired(DateOnly today) =>
        (Status == ExamStatus.Completed && ValidUntil is { } until && until < today)
        || (Status == ExamStatus.Scheduled && ScheduledFor is { } when && TodayOf(when) < today);

    /// <summary>Dia (UTC) de um instante: a mesma referência da validade e da vigilância.</summary>
    public static DateOnly TodayOf(DateTimeOffset instant) => DateOnly.FromDateTime(instant.UtcDateTime);

    public static Result<OccupationalExam> Request(
        Guid id,
        Guid tenantId,
        Guid companyId,
        Guid workerId,
        ExamKind kind,
        Guid requestedBy,
        DateTimeOffset? scheduledFor,
        IReadOnlyCollection<ExamType> examTypes,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(examTypes);
        if (tenantId == Guid.Empty || companyId == Guid.Empty || workerId == Guid.Empty)
        {
            throw new ArgumentException("O tenant, a empresa e o trabalhador são obrigatórios.");
        }

        if (!Enum.IsDefined(kind))
        {
            return OccupationalExamErrors.KindInvalid;
        }

        if (examTypes.Count == 0)
        {
            return OccupationalExamErrors.ItemsRequired;
        }

        if (examTypes.Count > MaxItems)
        {
            return OccupationalExamErrors.TooManyItems;
        }

        if (scheduledFor is { } when && TodayOf(when) < TodayOf(now))
        {
            return OccupationalExamErrors.ScheduledInPast;
        }

        var exam = new OccupationalExam(id, tenantId, companyId, workerId, kind, requestedBy, scheduledFor, now);
        foreach (var type in examTypes.DistinctBy(t => t.Id))
        {
            var added = exam.AddItemInternal(type);
            if (added.IsFailure)
            {
                return added.Error;
            }
        }

        exam.Raise(new ExamRequested(exam.Id, tenantId, workerId, kind));
        return exam;
    }

    public Result Schedule(DateTimeOffset when, DateTimeOffset now)
    {
        if (Locked(now) is { } locked)
        {
            return Result.Failure(locked);
        }

        if (TodayOf(when) < TodayOf(now))
        {
            return Result.Failure(OccupationalExamErrors.ScheduledInPast);
        }

        ScheduledFor = when;
        Status = ExamStatus.Scheduled;
        ActivityAt = now;
        return Result.Success();
    }

    public Result AddItem(ExamType type, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (Locked(now) is { } locked)
        {
            return Result.Failure(locked);
        }

        if (_items.Count >= MaxItems)
        {
            return Result.Failure(OccupationalExamErrors.TooManyItems);
        }

        if (_items.Any(i => i.ExamTypeId == type.Id))
        {
            return Result.Failure(OccupationalExamErrors.ItemDuplicated);
        }

        var added = AddItemInternal(type);
        if (added.IsSuccess)
        {
            ActivityAt = now;
        }

        return added;
    }

    /// <summary>Retira um exame complementar ainda sem resultado. Fica sempre pelo menos um.</summary>
    public Result RemoveItem(Guid itemId, DateTimeOffset now)
    {
        if (Locked(now) is { } locked)
        {
            return Result.Failure(locked);
        }

        var item = _items.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return Result.Failure(OccupationalExamErrors.ItemNotFound);
        }

        if (item.HasResult)
        {
            return Result.Failure(OccupationalExamErrors.ItemHasResult);
        }

        if (_items.Count == 1)
        {
            return Result.Failure(OccupationalExamErrors.ItemsRequired);
        }

        _items.Remove(item);
        ActivityAt = now;
        return Result.Success();
    }

    /// <summary>Regista (ou corrige, enquanto o exame está aberto) o resultado de um exame complementar.</summary>
    public Result RecordResult(Guid itemId, ExamItemOutcome outcome, string? result, DateTimeOffset? performedAt, Guid recordedBy, DateTimeOffset now)
    {
        if (Locked(now) is { } locked)
        {
            return Result.Failure(locked);
        }

        var item = _items.FirstOrDefault(i => i.Id == itemId);
        if (item is null)
        {
            return Result.Failure(OccupationalExamErrors.ItemNotFound);
        }

        if (outcome == ExamItemOutcome.Pending || !Enum.IsDefined(outcome))
        {
            return Result.Failure(OccupationalExamErrors.OutcomeInvalid);
        }

        var text = Optional(result);
        if (text is { Length: > ExamItem.ResultMaxLength })
        {
            return Result.Failure(OccupationalExamErrors.ResultTooLong);
        }

        var when = performedAt ?? now;
        if (when > now.AddMinutes(5))
        {
            return Result.Failure(OccupationalExamErrors.PerformedInFuture);
        }

        item.Record(outcome, text, when, recordedBy);
        ActivityAt = now;
        return Result.Success();
    }

    /// <summary>
    /// Conclui o exame e emite a aptidão. Exige todos os exames complementares com resultado. Apto (com ou sem
    /// restrições) exige validade futura, excepto no exame de saída; apto com restrições exige as restrições.
    /// </summary>
    public Result Complete(
        Aptitude aptitude,
        string? clinicalNotes,
        string? restrictions,
        string? recommendations,
        DateOnly? validUntil,
        Guid examinedBy,
        DateTimeOffset now)
    {
        if (Locked(now) is { } locked)
        {
            return Result.Failure(locked);
        }

        if (!Enum.IsDefined(aptitude))
        {
            return Result.Failure(OccupationalExamErrors.AptitudeInvalid);
        }

        if (_items.Any(i => !i.HasResult))
        {
            return Result.Failure(OccupationalExamErrors.ResultsPending);
        }

        var notes = Optional(clinicalNotes);
        var limits = Optional(restrictions);
        var advice = Optional(recommendations);
        if (notes is { Length: > ClinicalNotesMaxLength } || limits is { Length: > RestrictionsMaxLength } || advice is { Length: > RecommendationsMaxLength })
        {
            return Result.Failure(OccupationalExamErrors.TextTooLong);
        }

        if (aptitude == Exams.Aptitude.FitWithRestrictions && limits is null)
        {
            return Result.Failure(OccupationalExamErrors.RestrictionsRequired);
        }

        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var needsValidity = aptitude is Exams.Aptitude.Fit or Exams.Aptitude.FitWithRestrictions && Kind != ExamKind.Dismissal;
        if (needsValidity && validUntil is null)
        {
            return Result.Failure(OccupationalExamErrors.ValidityRequired);
        }

        if (validUntil is { } until && until <= today)
        {
            return Result.Failure(OccupationalExamErrors.ValidityInPast);
        }

        Aptitude = aptitude;
        ClinicalNotes = notes;
        Restrictions = limits;
        Recommendations = advice;
        ValidUntil = aptitude == Exams.Aptitude.Unfit ? null : validUntil;
        ExaminedBy = examinedBy;
        CompletedAt = now;
        Status = ExamStatus.Completed;
        ActivityAt = now;
        Raise(new ExamCompleted(Id, TenantId, WorkerId, aptitude, ValidUntil));
        return Result.Success();
    }

    public Result Cancel(string? reason, DateTimeOffset now)
    {
        if (Locked(now) is { } locked)
        {
            return Result.Failure(locked);
        }

        var text = Optional(reason);
        if (text is null || text.Length > CancellationReasonMaxLength)
        {
            return Result.Failure(OccupationalExamErrors.CancellationReasonRequired);
        }

        CancellationReason = text;
        Status = ExamStatus.Cancelled;
        ActivityAt = now;
        Raise(new ExamCancelled(Id, TenantId, WorkerId));
        return Result.Success();
    }

    /// <summary>Concluído ou cancelado: fechado; fora da data: histórico. Em ambos os casos não muda.</summary>
    private Error? Locked(DateTimeOffset now) =>
        !IsOpen ? OccupationalExamErrors.Closed : IsExpired(TodayOf(now)) ? OccupationalExamErrors.Expired : null;

    private Result AddItemInternal(ExamType type)
    {
        if (type.TenantId != TenantId)
        {
            return Result.Failure(ExamTypeErrors.NotFound);
        }

        if (!type.IsActive)
        {
            return Result.Failure(ExamTypeErrors.Inactive);
        }

        _items.Add(new ExamItem(Guid.CreateVersion7(), TenantId, type.Id, type.Name));
        return Result.Success();
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public static class OccupationalExamErrors
{
    public static readonly Error KindInvalid =
        Error.Validation("CLINICAL.EXAM.KIND_INVALID", "Tipo de exame inválido.");

    public static readonly Error ItemsRequired =
        Error.Validation("CLINICAL.EXAM.ITEMS_REQUIRED", "Escolha pelo menos um exame complementar.");

    public static readonly Error TooManyItems =
        Error.Validation("CLINICAL.EXAM.TOO_MANY_ITEMS", "Um exame tem no máximo 30 exames complementares.");

    public static readonly Error ItemDuplicated =
        Error.Conflict("CLINICAL.EXAM.ITEM_DUPLICATED", "Este exame complementar já foi pedido.");

    public static readonly Error ItemNotFound =
        Error.NotFound("CLINICAL.EXAM.ITEM_NOT_FOUND", "O exame complementar não existe neste exame.");

    public static readonly Error ItemHasResult =
        Error.Conflict("CLINICAL.EXAM.ITEM_HAS_RESULT", "Este exame complementar já tem resultado e não pode ser retirado.");

    public static readonly Error OutcomeInvalid =
        Error.Validation("CLINICAL.EXAM.OUTCOME_INVALID", "Indique se o resultado é normal ou alterado.");

    public static readonly Error ResultTooLong =
        Error.Validation("CLINICAL.EXAM.RESULT_TOO_LONG", "O resultado tem no máximo 2000 caracteres.");

    public static readonly Error PerformedInFuture =
        Error.Validation("CLINICAL.EXAM.PERFORMED_IN_FUTURE", "A data de realização não pode ser no futuro.");

    public static readonly Error AptitudeInvalid =
        Error.Validation("CLINICAL.EXAM.APTITUDE_INVALID", "Indique a aptidão.");

    public static readonly Error ResultsPending =
        Error.Unprocessable("CLINICAL.EXAM.RESULTS_PENDING", "Há exames complementares sem resultado: registe-os antes de concluir.");

    public static readonly Error TextTooLong =
        Error.Validation("CLINICAL.EXAM.TEXT_TOO_LONG", "Notas até 4000 caracteres; restrições e recomendações até 1000.");

    public static readonly Error RestrictionsRequired =
        Error.Validation("CLINICAL.EXAM.RESTRICTIONS_REQUIRED", "Indique as restrições de quem fica apto com restrições.");

    public static readonly Error ValidityRequired =
        Error.Validation("CLINICAL.EXAM.VALIDITY_REQUIRED", "Indique até quando vale a aptidão (data do próximo exame).");

    public static readonly Error ValidityInPast =
        Error.Validation("CLINICAL.EXAM.VALIDITY_IN_PAST", "A validade tem de ser uma data futura.");

    public static readonly Error CancellationReasonRequired =
        Error.Validation("CLINICAL.EXAM.CANCELLATION_REASON_REQUIRED", "Indique o motivo do cancelamento (até 500 caracteres).");

    public static readonly Error Closed =
        Error.Conflict("CLINICAL.EXAM.CLOSED", "O exame já foi concluído ou cancelado e não pode mudar.");

    public static readonly Error Expired =
        Error.Conflict("CLINICAL.EXAM.EXPIRED", "A data marcada já passou: o exame passou ao histórico e não pode mudar. Solicite um novo exame.");

    public static readonly Error ScheduledInPast =
        Error.Validation("CLINICAL.EXAM.SCHEDULED_IN_PAST", "A data marcada não pode ser num dia que já passou.");

    public static readonly Error WorkerInactive =
        Error.Unprocessable("CLINICAL.EXAM.WORKER_INACTIVE", "O trabalhador está inactivo: reactive-o antes de pedir exames.");

    // 404 também noutro tenant ou fora do âmbito de empresas: não revela a existência (anti-IDOR).
    public static readonly Error NotFound =
        Error.NotFound("CLINICAL.EXAM.NOT_FOUND", "O exame não existe.");
}
