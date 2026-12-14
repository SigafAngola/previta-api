using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Identity.RevokeMember;

/// <summary>Retirar a um membro o acesso ao tenant activo. A conta mantém-se; o acesso acaba no pedido seguinte.</summary>
public sealed record RevokeMemberCommand(Guid MembershipId, long? ExpectedVersion) : ICommand<MemberView>, IAuditedRequest
{
    public const string AuditAction = "identity.member_revoke";

    string IAuditedRequest.AuditAction => AuditAction;
}
