using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.GetExam;

internal sealed class GetExamQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetExamQuery>(access, Permissions.ClinicalExamsRead);
