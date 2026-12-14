using Previta.Application.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Identity.Ports;

/// <summary>
/// Porta de persistência do agregado Membership. As memberships são lidas antes de existir tenant activo
/// (para o resolver), por isso cada método filtra explicitamente por utilizador ou tenant, sem depender do filtro global.
/// </summary>
public interface IMembershipRepository
{
    Task<IReadOnlyList<Membership>> ListActiveForUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<Membership?> GetActiveAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(Guid userId, Guid tenantId, CancellationToken cancellationToken);

    /// <summary>Membership (activa ou revogada) de um tenant concreto; de outro tenant devolve nulo.</summary>
    Task<Membership?> GetInTenantAsync(Guid tenantId, Guid membershipId, CancellationToken cancellationToken);

    /// <summary>Modelo de leitura da listagem de membros (membership + utilizador).</summary>
    Task<PagedResult<MemberView>> ListForTenantAsync(Guid tenantId, MemberListQuery query, CancellationToken cancellationToken);

    void Add(Membership membership);
}

/// <summary>
/// Filtros da listagem de membros, além de paginação, ordenação e pesquisa (q = nome ou email).
/// <paramref name="WithinScope"/>: só membros com âmbito não vazio contido neste (quem pede é um MANAGER).
/// </summary>
public sealed record MemberListQuery(PageRequest Page, string? Role, MembershipStatus? Status, IReadOnlyList<Guid>? WithinScope = null);

public static class MemberSorting
{
    public const string DisplayName = "displayName";
    public const string Email = "email";
    public const string CreatedAt = "createdAt";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { DisplayName, Email, CreatedAt }, DisplayName);
}
