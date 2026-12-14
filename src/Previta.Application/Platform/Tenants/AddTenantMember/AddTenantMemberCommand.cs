using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Identity;
using Previta.Application.Security;
using Previta.Domain.Identity;

namespace Previta.Application.Platform.Tenants.AddTenantMember;

/// <summary>
/// Adicionar um membro (por exemplo o primeiro TENANT_ADMIN) a um tenant indicado na rota. Só equipa PREVITA;
/// os administradores do tenant usam <c>AddMemberCommand</c>, limitado ao tenant activo.
/// </summary>
public sealed record AddTenantMemberCommand(
    Guid TenantId,
    string? Email,
    string? DisplayName,
    string? InitialPassword,
    IReadOnlyList<string>? Roles,
    IReadOnlyList<Guid>? CompanyScope) : ICommand<MemberView>, IMemberRegistration, IAuditedRequest
{
    string IAuditedRequest.AuditAction => MemberEnrollment.AuditAction;
}

internal sealed class AddTenantMemberCommandAuthorizer(AccessControl access) : IAuthorizer<AddTenantMemberCommand>
{
    public Task<AccessDecision> AuthorizeAsync(AddTenantMemberCommand request, CancellationToken cancellationToken) =>
        Task.FromResult(access.CanOnPlatform(Permissions.PlatformTenantsManage));
}

internal sealed class AddTenantMemberCommandValidator(AuthOptions options) : MemberRegistrationValidator<AddTenantMemberCommand>(options);

internal sealed class AddTenantMemberCommandHandler(MemberEnrollment enrollment) : ICommandHandler<AddTenantMemberCommand, MemberView>
{
    public async Task<UseCaseResult<MemberView>> HandleAsync(AddTenantMemberCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Sem contexto de tenant, as empresas do âmbito não são verificáveis aqui: a equipa PREVITA cria
        // apenas memberships sem âmbito; o âmbito é depois gerido pelos administradores do tenant.
        if (request.CompanyScope is { Count: > 0 })
        {
            return IdentityErrors.ScopeOutsideOwn;
        }

        return await enrollment.EnrollAsync(request.TenantId, request, [], cancellationToken, allowSuspendedTenant: true);
    }
}
