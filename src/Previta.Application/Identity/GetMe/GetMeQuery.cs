using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;

namespace Previta.Application.Identity.GetMe;

/// <summary>Utilizador autenticado, memberships activas e permissões efectivas no tenant activo.</summary>
public sealed record GetMeQuery : IQuery<MeDto>, IRequireAuthenticatedUser;

public sealed record MeDto(
    Guid Id,
    string Email,
    string DisplayName,
    Guid? ActiveTenantId,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<MembershipSummaryDto> Memberships);

/// <summary>Membership activa com o nome e o estado do tenant, para o cliente mostrar e escolher a organização.</summary>
public sealed record MembershipSummaryDto(
    Guid MembershipId,
    Guid TenantId,
    string TenantName,
    string TenantCode,
    string TenantStatus,
    IReadOnlyList<string> Roles,
    IReadOnlyList<Guid> CompanyScope);
