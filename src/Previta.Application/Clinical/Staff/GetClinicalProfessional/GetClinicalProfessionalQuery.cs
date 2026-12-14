using Previta.Application.Abstractions.Messaging;
using Previta.Application.Clinical.Staff.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.Staff;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Staff.GetClinicalProfessional;

/// <summary>Um profissional do corpo clínico, pelo utilizador. 404 se não tiver papel clínico nesta organização.</summary>
public sealed record GetClinicalProfessionalQuery(Guid UserId) : IQuery<ClinicalStaffDto>;

internal sealed class GetClinicalProfessionalQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetClinicalProfessionalQuery>(access, Permissions.ClinicalStaffRead);

internal sealed class GetClinicalProfessionalQueryHandler(ITenantContext context, IClinicalStaffRepository staff)
    : IQueryHandler<GetClinicalProfessionalQuery, ClinicalStaffDto>
{
    public async Task<UseCaseResult<ClinicalStaffDto>> HandleAsync(GetClinicalProfessionalQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is null)
        {
            return AccessErrors.TenantRequired;
        }

        return await staff.FindAsync(request.UserId, cancellationToken) is { } professional
            ? UseCaseResult<ClinicalStaffDto>.Success(professional)
            : ClinicalStaffErrors.NotFound;
    }
}
