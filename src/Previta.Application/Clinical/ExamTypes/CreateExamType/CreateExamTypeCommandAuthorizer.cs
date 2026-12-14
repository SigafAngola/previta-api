using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.ExamTypes.CreateExamType;

internal sealed class CreateExamTypeCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<CreateExamTypeCommand>(access, Permissions.ClinicalCatalogManage);
