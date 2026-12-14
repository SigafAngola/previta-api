using Previta.Application.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.Ports;

/// <summary>Porta de persistência do agregado Session (e dos seus refresh tokens).</summary>
public interface ISessionRepository
{
    Task<Session?> GetAsync(Guid sessionId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Session>> ListActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    Task<PagedResult<Session>> ListActiveForUserAsync(
        Guid userId,
        DateTimeOffset now,
        PageRequest page,
        CancellationToken cancellationToken);

    /// <summary>Procura o token pelo hash e devolve-o com a respectiva sessão.</summary>
    Task<(RefreshToken Token, Session Session)?> FindByTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken);

    /// <summary>
    /// Marca o token como consumido de forma atómica. Devolve <c>false</c> se já tinha sido consumido
    /// (pedido concorrente ou reutilização).
    /// </summary>
    Task<bool> TryConsumeAsync(Guid tokenId, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(Session session);
}
