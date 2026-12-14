namespace Previta.Application.Clinical.Surveillance.Ports;

/// <summary>Envio do resumo semanal de exames vencidos e a vencer.</summary>
public interface ISurveillanceDigestEmails
{
    Task SendAsync(SurveillanceDigestEmail email, CancellationToken cancellationToken);
}

/// <param name="Expired">Os vencidos mostrados (os mais antigos primeiro), até <c>MaxItems</c>.</param>
/// <param name="Expiring">Os que vencem nos próximos 30 dias, os mais próximos primeiro.</param>
public sealed record SurveillanceDigestEmail(
    string To,
    string DisplayName,
    string OrganizationName,
    DateOnly Today,
    DigestTotals Totals,
    IReadOnlyList<DigestCompanyLine> Companies,
    IReadOnlyList<DigestItem> Expired,
    int MoreExpired,
    IReadOnlyList<DigestItem> Expiring,
    int MoreExpiring);

public sealed record DigestTotals(int ActiveWorkers, int Expired, int Expiring, int NeverExamined, int CompliancePercent);

public sealed record DigestCompanyLine(string Name, DigestTotals Totals);

/// <param name="DaysToExpiry">Negativo = vencido há esses dias.</param>
public sealed record DigestItem(
    string WorkerName,
    string? DocumentNumber,
    string CompanyName,
    DateOnly ValidUntil,
    int DaysToExpiry,
    DateTimeOffset? NextScheduledFor,
    bool HasPendingRequest);
