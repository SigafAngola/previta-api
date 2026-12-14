using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.ListExams;

internal sealed class ListExamsQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ListExamsQuery>(access, Permissions.ClinicalExamsRead);
