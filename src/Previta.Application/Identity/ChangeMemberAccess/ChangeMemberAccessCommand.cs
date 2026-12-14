using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Identity.ChangeMemberAccess;

/// <summary>Substituir os papéis e o âmbito de empresas de um membro do tenant activo.</summary>
public sealed record ChangeMemberAccessCommand(Guid MembershipId, IReadOnlyList<string>? Roles, IReadOnlyList<Guid>? CompanyScope, long? ExpectedVersion)
    : ICommand<MemberView>, IAuditedRequest
{
    public const string AuditAction = "identity.member_change";

    string IAuditedRequest.AuditAction => AuditAction;
}
