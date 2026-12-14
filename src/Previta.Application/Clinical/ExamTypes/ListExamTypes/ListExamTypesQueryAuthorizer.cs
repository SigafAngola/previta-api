using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.ExamTypes.ListExamTypes;

internal sealed class ListExamTypesQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ListExamTypesQuery>(access, Permissions.ClinicalExamsRead);
