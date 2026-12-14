using Previta.Domain.Identity;

namespace Previta.Application.Identity;

/// <summary>Membro de um tenant: membership com os dados de apresentação do utilizador.</summary>
public sealed record MemberView(Guid MembershipId, Guid UserId, string Email, string DisplayName, IReadOnlyList<string> Roles, IReadOnlyList<Guid> CompanyScope, string Status, long Version)
{
    public static MemberView From(Membership membership, User user)
    {
        ArgumentNullException.ThrowIfNull(membership);
        ArgumentNullException.ThrowIfNull(user);
        return new(membership.Id, user.Id, user.Email.Value, user.DisplayName, membership.Roles, membership.CompanyScope, membership.Status.ToString(), membership.Version);
    }
}
