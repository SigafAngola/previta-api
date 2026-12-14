using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Domain.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Identity;

/// <summary>Converte os parâmetros de listagem de membros (ADR-016) na consulta da porta, com erros estáveis.</summary>
internal static class MemberListFilters
{
    public static Result<MemberListQuery> Parse(int? page, int? pageSize, string? sort, string? search, string? role, string? status)
    {
        var pageRequest = PageRequest.Create(page, pageSize, sort, search, MemberSorting.Options);
        if (pageRequest.IsFailure)
        {
            return pageRequest.Error;
        }

        var normalizedRole = string.IsNullOrWhiteSpace(role) ? null : role.Trim().ToUpperInvariant();
        if (normalizedRole is not null && !Roles.Tenant.ContainsKey(normalizedRole))
        {
            return IdentityErrors.UnknownRole;
        }

        var parsedStatus = FilterParsing.ParseEnum<MembershipStatus>(status, "status");
        return parsedStatus.IsFailure
            ? parsedStatus.Error
            : new MemberListQuery(pageRequest.Value, normalizedRole, parsedStatus.Value);
    }
}
