using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Identity.ListMembers;

/// <summary>Membros do tenant activo, paginados (ADR-016). Filtros opcionais por papel e estado.</summary>
public sealed record ListMembersQuery(int? Page, int? PageSize, string? Sort, string? Search, string? Role, string? Status)
    : IQuery<PagedResult<MemberView>>;
