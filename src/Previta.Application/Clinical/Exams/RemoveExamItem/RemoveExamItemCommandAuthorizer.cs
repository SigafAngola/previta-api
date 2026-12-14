using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.RemoveExamItem;

internal sealed class RemoveExamItemCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<RemoveExamItemCommand>(access, Permissions.ClinicalExamsManage);
