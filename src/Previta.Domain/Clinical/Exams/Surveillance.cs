namespace Previta.Domain.Clinical.Exams;

/// <summary>
/// Situação da vigilância de saúde de um trabalhador activo, pelo último exame concluído:
/// quem não tem exame ou tem a aptidão vencida está em falta (não conforme).
/// </summary>
public enum SurveillanceStatus
{
    /// <summary>Aptidão válida por mais de <see cref="Surveillance.ExpiringDays"/> dias (ou sem data de validade).</summary>
    Valid,

    /// <summary>Aptidão vence nos próximos <see cref="Surveillance.ExpiringDays"/> dias: alerta para marcar o periódico.</summary>
    Expiring,

    /// <summary>A data de validade já passou.</summary>
    Expired,

    /// <summary>Nunca concluiu um exame.</summary>
    NeverExamined,
}

/// <summary>Resultado do último exame: aprovado (apto, com ou sem restrições) ou reprovado (inapto).</summary>
public enum ExamOutcome
{
    Approved,
    Failed,
}

public static class Surveillance
{
    /// <summary>Um mês: a partir daqui a aptidão está "prestes a vencer".</summary>
    public const int ExpiringDays = 30;

    /// <summary>A aptidão vale até ao fim do dia indicado; vencida a partir do dia seguinte.</summary>
    public static SurveillanceStatus StatusOf(bool examined, DateOnly? validUntil, DateOnly today)
    {
        if (!examined)
        {
            return SurveillanceStatus.NeverExamined;
        }

        if (validUntil is not { } until)
        {
            return SurveillanceStatus.Valid;
        }

        if (until < today)
        {
            return SurveillanceStatus.Expired;
        }

        return until <= today.AddDays(ExpiringDays) ? SurveillanceStatus.Expiring : SurveillanceStatus.Valid;
    }

    public static ExamOutcome? OutcomeOf(Aptitude? aptitude) => aptitude switch
    {
        Aptitude.Fit or Aptitude.FitWithRestrictions => ExamOutcome.Approved,
        Aptitude.TemporarilyUnfit or Aptitude.Unfit => ExamOutcome.Failed,
        _ => null,
    };

    /// <summary>Em conformidade = não está vencido nem sem exame.</summary>
    public static bool IsCompliant(SurveillanceStatus status) => status is SurveillanceStatus.Valid or SurveillanceStatus.Expiring;

    /// <summary>Percentagem inteira de trabalhadores activos em conformidade (100 sem trabalhadores).</summary>
    public static int CompliancePercent(int activeWorkers, int expired, int neverExamined) =>
        activeWorkers <= 0 ? 100 : (int)Math.Floor(100.0 * (activeWorkers - expired - neverExamined) / activeWorkers);
}
