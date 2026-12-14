using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.CancelExam;

internal sealed class CancelExamCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<CancelExamCommand>(access, Permissions.ClinicalExamsManage);
