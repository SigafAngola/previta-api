using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Identity.RevokeMember;

internal sealed class RevokeMemberCommandHandler(MemberAdministration administration) : ICommandHandler<RevokeMemberCommand, MemberView>
{
    public Task<UseCaseResult<MemberView>> HandleAsync(RevokeMemberCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return administration.ChangeAsync(
            request.MembershipId,
            request.ExpectedVersion,
            RevokeMemberCommand.AuditAction,
            membership => membership.Revoke(),
            cancellationToken);
    }
}
