using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Exams.RequestExam;

/// <summary>
/// Pedir exige <see cref="Permissions.ClinicalExamsManage"/>. Pedir já com data e hora é marcar, e isso só a
/// prestadora faz (<see cref="Permissions.ClinicalExamsSchedule"/>): a empresa cliente pede sem data.
/// </summary>
internal sealed class RequestExamCommandAuthorizer(AccessControl access) : IAuthorizer<RequestExamCommand>
{
    public Task<AccessDecision> AuthorizeAsync(RequestExamCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var manage = access.CanInTenant(Permissions.ClinicalExamsManage);
        return Task.FromResult(manage.Allowed && request.ScheduledFor is not null
            ? access.CanInTenant(Permissions.ClinicalExamsSchedule)
            : manage);
    }
}
