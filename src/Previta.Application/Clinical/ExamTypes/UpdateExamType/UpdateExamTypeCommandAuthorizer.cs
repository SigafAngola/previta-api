using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.ExamTypes.UpdateExamType;

internal sealed class UpdateExamTypeCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<UpdateExamTypeCommand>(access, Permissions.ClinicalCatalogManage);
