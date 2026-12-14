using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.ExamTypes.LoadDefaultExamTypes;

internal sealed class LoadDefaultExamTypesCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<LoadDefaultExamTypesCommand>(access, Permissions.ClinicalCatalogManage);
