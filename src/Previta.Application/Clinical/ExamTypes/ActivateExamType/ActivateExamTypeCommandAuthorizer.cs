using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.ExamTypes.ActivateExamType;

internal sealed class ActivateExamTypeCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ActivateExamTypeCommand>(access, Permissions.ClinicalCatalogManage);
