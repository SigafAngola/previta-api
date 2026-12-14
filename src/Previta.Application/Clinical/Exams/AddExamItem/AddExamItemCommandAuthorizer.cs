using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.AddExamItem;

internal sealed class AddExamItemCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<AddExamItemCommand>(access, Permissions.ClinicalExamsManage);
