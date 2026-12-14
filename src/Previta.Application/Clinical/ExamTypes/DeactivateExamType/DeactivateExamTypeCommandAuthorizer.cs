using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.ExamTypes.DeactivateExamType;

internal sealed class DeactivateExamTypeCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<DeactivateExamTypeCommand>(access, Permissions.ClinicalCatalogManage);
