using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.ScheduleExam;

internal sealed class ScheduleExamCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ScheduleExamCommand>(access, Permissions.ClinicalExamsSchedule);
