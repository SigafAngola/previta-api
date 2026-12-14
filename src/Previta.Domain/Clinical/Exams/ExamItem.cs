using Previta.Domain.Common;

namespace Previta.Domain.Clinical.Exams;

/// <summary>
/// Exame complementar pedido dentro de um exame de medicina do trabalho. Guarda o nome do catálogo no momento
/// do pedido, para o histórico não mudar se o catálogo mudar. O resultado é dado clínico.
/// </summary>
public sealed class ExamItem : Entity
{
    public const int ResultMaxLength = 2000;

    internal ExamItem(Guid id, Guid tenantId, Guid examTypeId, string name)
        : base(id)
    {
        TenantId = tenantId;
        ExamTypeId = examTypeId;
        Name = name;
        Outcome = ExamItemOutcome.Pending;
    }

    private ExamItem()
    {
        Name = string.Empty;
    }

    /// <summary>Só para a política RLS da tabela; o filtro de tenant vem do exame.</summary>
    public Guid TenantId { get; private set; }

    public Guid ExamTypeId { get; private set; }

    public string Name { get; private set; }

    public ExamItemOutcome Outcome { get; private set; }

    public string? Result { get; private set; }

    public DateTimeOffset? PerformedAt { get; private set; }

    public Guid? RecordedBy { get; private set; }

    public bool HasResult => Outcome != ExamItemOutcome.Pending;

    internal void Record(ExamItemOutcome outcome, string? result, DateTimeOffset performedAt, Guid recordedBy)
    {
        Outcome = outcome;
        Result = result;
        PerformedAt = performedAt;
        RecordedBy = recordedBy;
    }
}
