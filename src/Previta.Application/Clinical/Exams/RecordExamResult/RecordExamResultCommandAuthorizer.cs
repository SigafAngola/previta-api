using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.RecordExamResult;

internal sealed class RecordExamResultCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<RecordExamResultCommand>(access, Permissions.ClinicalResultsWrite);
