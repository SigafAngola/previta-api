using FluentValidation;
using Previta.Application.Auditing;
using Previta.Application.Common;
using Previta.Application.Organization.Companies;
using Previta.Application.Platform.Onboarding;
using Previta.Application.Platform.Tenants;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Identity;

/// <summary>
/// Adicionar um membro a um tenant. <see cref="PlatformTenantId"/> só é usado pela rota de plataforma;
/// na rota do tenant o tenant vem sempre do contexto autenticado.
/// </summary>
public sealed record AddMemberCommand(
    string? Email,
    string? DisplayName,
    string? InitialPassword,
    IReadOnlyList<string>? Roles,
    IReadOnlyList<Guid>? CompanyScope,
    Guid? PlatformTenantId = null);

public sealed class AddMemberValidator : AbstractValidator<AddMemberCommand>
{
    public AddMemberValidator(AuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        RuleFor(c => c.Email).NotEmpty().MaximumLength(EmailAddress.MaxLength);
        RuleFor(c => c.DisplayName).NotEmpty().MaximumLength(User.DisplayNameMaxLength);
        RuleFor(c => c.InitialPassword).NotEmpty().MinimumLength(options.MinPasswordLength).MaximumLength(1024);
        RuleFor(c => c.Roles).NotEmpty();
        RuleFor(c => c.CompanyScope).Must(s => s is null || s.Count <= 100);
    }
}

public sealed class AddMemberHandler(
    IValidator<AddMemberCommand> validator,
    ITenantContext context,
    AccessControl access,
    ITenantRepository tenants,
    IUserRepository users,
    IMembershipRepository memberships,
    ICompanyRepository companies,
    IPasswordHasher passwords,
    IWelcomeEmails emails,
    IAuditWriter audit,
    IUnitOfWork unitOfWork)
{
    public async Task<UseCaseResult<MemberView>> HandleAsync(AddMemberCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        AccessDecision decision;
        Guid tenantId;
        if (command.PlatformTenantId is { } platformTenant)
        {
            decision = access.CanOnPlatform(Domain.Identity.Permissions.PlatformTenantsManage);
            tenantId = platformTenant;
        }
        else
        {
            decision = access.CanInTenant(Domain.Identity.Permissions.MembersManage);
            tenantId = context.TenantId ?? Guid.Empty;
        }

        if (!decision.Allowed)
        {
            await audit.WriteAsync(new AuditEntry("identity.member_add", AuditOutcomes.Denied, context.TenantId, context.UserId, Reason: decision.Reason), cancellationToken);
            return AccessControl.ToError(decision, context);
        }

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<MemberView>.Invalid(validation.ToError());
        }

        var tenant = await tenants.GetByIdAsync(tenantId, cancellationToken);
        if (tenant is null || tenant.Status != TenantStatus.Active)
        {
            return TenantErrors.NotFound;
        }

        var scope = command.CompanyScope ?? [];
        if (scope.Count > 0 && (command.PlatformTenantId is not null || !await companies.AllExistInCurrentTenantAsync(scope, cancellationToken)))
        {
            return Domain.Organization.Companies.CompanyErrors.NotFound;
        }

        var email = EmailAddress.Create(command.Email);
        if (email.IsFailure)
        {
            return email.Error;
        }

        var user = await users.GetByEmailAsync(email.Value, cancellationToken);
        var isNewAccount = user is null;
        if (user is null)
        {
            // A password inicial só é usada se o utilizador ainda não existir; nunca altera a de uma conta existente.
            var created = User.Create(Guid.CreateVersion7(), command.Email, command.DisplayName, passwords.Hash(command.InitialPassword!));
            if (created.IsFailure)
            {
                return created.Error;
            }

            user = created.Value;
            users.Add(user);
        }
        else if (await memberships.ExistsAsync(user.Id, tenantId, cancellationToken))
        {
            return IdentityErrors.MembershipExists;
        }

        var membership = Membership.Create(Guid.CreateVersion7(), tenantId, user.Id, command.Roles, scope);
        if (membership.IsFailure)
        {
            return membership.Error;
        }

        memberships.Add(membership.Value);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return IdentityErrors.MembershipExists;
        }

        await audit.WriteAsync(
            new AuditEntry("identity.member_add", AuditOutcomes.Success, tenantId, context.UserId, "membership", membership.Value.Id, string.Join(',', membership.Value.Roles)),
            cancellationToken);

        var m = membership.Value;

        // A password inicial nunca vai no email: o administrador comunica-a por outro canal ou o utilizador
        // usa "Esqueci-me da password".
        await emails.SendUserWelcomeAsync(new UserWelcomeEmail(user.Email.Value, user.DisplayName, tenant.Name, m.Roles, isNewAccount), cancellationToken);

        return UseCaseResult<MemberView>.Success(new MemberView(m.Id, user.Id, user.Email.Value, user.DisplayName, m.Roles, m.CompanyScope, m.Status.ToString()));
    }
}

public sealed class ListMembersHandler(ITenantContext context, AccessControl access, IMembershipRepository memberships)
{
    public async Task<UseCaseResult<PagedResult<MemberView>>> HandleAsync(
        int? page, int? pageSize, string? sort, string? search, string? role, string? status, CancellationToken cancellationToken)
    {
        var decision = access.CanInTenant(Domain.Identity.Permissions.MembersRead);
        if (!decision.Allowed)
        {
            return AccessControl.ToError(decision, context);
        }

        var request = PageRequest.Create(page, pageSize, sort, search, MemberSorting.Options);
        if (request.IsFailure)
        {
            return request.Error;
        }

        var normalizedRole = string.IsNullOrWhiteSpace(role) ? null : role.Trim().ToUpperInvariant();
        if (normalizedRole is not null && !Domain.Identity.Roles.Tenant.ContainsKey(normalizedRole))
        {
            return IdentityErrors.UnknownRole;
        }

        var parsedStatus = FilterParsing.ParseEnum<MembershipStatus>(status, "status");
        if (parsedStatus.IsFailure)
        {
            return parsedStatus.Error;
        }

        var result = await memberships.ListForTenantAsync(context.TenantId!.Value, new MemberListQuery(request.Value, normalizedRole, parsedStatus.Value), cancellationToken);
        return UseCaseResult<PagedResult<MemberView>>.Success(result);
    }
}
