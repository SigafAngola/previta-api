using Previta.Application.Common;
using Previta.Application.Security;

namespace Previta.Application.Identity;

public sealed record MeDto(
    Guid Id,
    string Email,
    string DisplayName,
    string? PlatformRole,
    Guid? ActiveTenantId,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<MembershipSummaryDto> Memberships);

public sealed record MembershipSummaryDto(Guid MembershipId, Guid TenantId, IReadOnlyList<string> Roles, IReadOnlyList<Guid> CompanyScope);

public sealed class GetMeHandler(ITenantContext context, IUserRepository users, IMembershipRepository memberships)
{
    public async Task<UseCaseResult<MeDto>> HandleAsync(CancellationToken cancellationToken)
    {
        if (context.UserId is not { } userId)
        {
            return AccessErrors.Unauthenticated;
        }

        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return AccessErrors.Unauthenticated;
        }

        var list = await memberships.ListActiveForUserAsync(userId, cancellationToken);
        return UseCaseResult<MeDto>.Success(new MeDto(
            user.Id,
            user.Email.Value,
            user.DisplayName,
            user.PlatformRole,
            context.TenantId,
            context.Permissions.Order(StringComparer.Ordinal).ToList(),
            list.Select(m => new MembershipSummaryDto(m.Id, m.TenantId, m.Roles, m.CompanyScope)).ToList()));
    }
}
