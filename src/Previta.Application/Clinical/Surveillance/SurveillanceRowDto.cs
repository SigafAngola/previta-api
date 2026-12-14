namespace Previta.Application.Clinical.Surveillance;

/// <summary>
/// Um trabalhador activo e a sua situação de vigilância. Só leva o que a entidade empregadora pode ver
/// (aptidão, restrições, validade), nunca resultados nem notas clínicas.
/// </summary>
/// <param name="Status">Valid, Expiring (vence em 30 dias), Expired ou NeverExamined.</param>
/// <param name="Compliant">Não está vencido nem sem exame.</param>
/// <param name="Outcome">Approved (apto) ou Failed (inapto), pelo último exame; nulo sem exame.</param>
/// <param name="DaysToExpiry">Dias até a aptidão vencer (negativo = vencida há esses dias); nulo sem validade.</param>
/// <param name="NextExamId">Exame já marcado (o mais próximo), para o RH saber que está tratado.</param>
/// <param name="HasPendingRequest">Há um pedido à espera de marcação pela clínica.</param>
public sealed record SurveillanceRowDto(
    Guid WorkerId,
    string WorkerName,
    string? DocumentNumber,
    string? JobTitle,
    Guid CompanyId,
    string CompanyName,
    string Status,
    bool Compliant,
    string? Outcome,
    Guid? LastExamId,
    string? LastKind,
    DateTimeOffset? LastCompletedAt,
    string? Aptitude,
    string? Restrictions,
    DateOnly? ValidUntil,
    int? DaysToExpiry,
    bool HasDocument,
    Guid? NextExamId,
    DateTimeOffset? NextScheduledFor,
    bool HasPendingRequest);
