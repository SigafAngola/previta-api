using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.CompleteExam;

internal sealed class CompleteExamCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<CompleteExamCommand>(access, Permissions.ClinicalAptitudeIssue);
