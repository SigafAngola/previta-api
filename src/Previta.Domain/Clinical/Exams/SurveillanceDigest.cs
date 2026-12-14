using Previta.Domain.Common;

namespace Previta.Domain.Clinical.Exams;

/// <summary>
/// Registo do resumo semanal de exames vencidos e a vencer enviado a um utilizador (RH ou administrador da empresa).
/// Garante um envio por semana, mesmo que o worker reinicie.
/// </summary>
public sealed class SurveillanceDigest : ITenantOwned
{
    private SurveillanceDigest()
    {
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>Segunda-feira da semana (hora de Luanda) a que o resumo diz respeito.</summary>
    public DateOnly WeekStart { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public int Expired { get; private set; }

    public int Expiring { get; private set; }

    public int NeverExamined { get; private set; }

    public static SurveillanceDigest Record(Guid tenantId, Guid userId, DateOnly weekStart, DateTimeOffset sentAt, int expired, int expiring, int neverExamined) =>
        new()
        {
            TenantId = tenantId,
            UserId = userId,
            WeekStart = weekStart,
            SentAt = sentAt,
            Expired = expired,
            Expiring = expiring,
            NeverExamined = neverExamined,
        };

    /// <summary>Segunda-feira da semana de <paramref name="day"/>.</summary>
    public static DateOnly WeekOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
}
