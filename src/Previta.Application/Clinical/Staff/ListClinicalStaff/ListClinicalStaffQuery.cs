using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.Staff.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.Staff;
using Previta.Domain.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Staff.ListClinicalStaff;

/// <summary>
/// Corpo clínico da organização. Filtros: role (OCCUPATIONAL_DOCTOR, NURSE, LABORATORY_TECHNICIAN), status
/// (Active ou Revoked; por omissão Active), registered (true/false) e q (nome, email ou cédula).
/// </summary>
public sealed record ListClinicalStaffQuery(
    int? Page,
    int? PageSize,
    string? Sort,
    string? Search,
    string? Role,
    string? Status,
    bool? Registered) : IQuery<PagedResult<ClinicalStaffDto>>;

internal sealed class ListClinicalStaffQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ListClinicalStaffQuery>(access, Permissions.ClinicalStaffRead);

internal sealed class ListClinicalStaffQueryHandler(ITenantContext context, IClinicalStaffRepository staff)
    : IQueryHandler<ListClinicalStaffQuery, PagedResult<ClinicalStaffDto>>
{
    public async Task<UseCaseResult<PagedResult<ClinicalStaffDto>>> HandleAsync(ListClinicalStaffQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is null)
        {
            return AccessErrors.TenantRequired;
        }

        var page = PageRequest.Create(request.Page, request.PageSize, request.Sort, request.Search, ClinicalStaffSorting.Options);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var role = request.Role?.Trim().ToUpperInvariant();
        if (!string.IsNullOrEmpty(role) && !Roles.Clinical.Contains(role))
        {
            return ClinicalStaffErrors.RoleInvalid;
        }

        var status = FilterParsing.ParseEnum<MembershipStatus>(request.Status ?? nameof(MembershipStatus.Active), "status");
        if (status.IsFailure)
        {
            return status.Error;
        }

        var filter = new ClinicalStaffFilter(string.IsNullOrEmpty(role) ? null : role, status.Value, request.Registered);
        return UseCaseResult<PagedResult<ClinicalStaffDto>>.Success(await staff.ListAsync(filter, page.Value, cancellationToken));
    }
}
