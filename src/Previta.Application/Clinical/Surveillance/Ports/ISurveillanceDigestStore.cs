using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Clinical.Surveillance.Ports;

/// <summary>Dados do resumo semanal no tenant activo (filtro global e RLS).</summary>
public interface ISurveillanceDigestStore
{
    /// <summary>Utilizadores activos com papel de RH ou de administrador da empresa, e o seu âmbito de empresas.</summary>
    Task<IReadOnlyList<DigestRecipient>> ListRecipientsAsync(CancellationToken cancellationToken);

    /// <summary>Trabalhadores activos das empresas activas, com o último exame concluído e o próximo marcado.</summary>
    /// <param name="companyIds">Âmbito; vazio = todas as empresas do tenant.</param>
    /// <param name="today">Dia (UTC) de referência: os marcados antes dele estão no histórico e não são o próximo exame.</param>
    Task<IReadOnlyList<DigestWorker>> ReadWorkersAsync(IReadOnlyList<Guid> companyIds, DateOnly today, CancellationToken cancellationToken);

    Task<bool> WasSentAsync(Guid userId, DateOnly weekStart, CancellationToken cancellationToken);

    void Add(SurveillanceDigest digest);
}

/// <param name="CompanyScope">Vazio = todas as empresas do tenant.</param>
public sealed record DigestRecipient(Guid UserId, string Email, string DisplayName, IReadOnlyList<Guid> CompanyScope);

public sealed record DigestWorker(
    Guid CompanyId,
    string CompanyName,
    string WorkerName,
    string? DocumentNumber,
    string? JobTitle,
    bool Examined,
    DateOnly? ValidUntil,
    DateTimeOffset? NextScheduledFor,
    bool HasPendingRequest);
