namespace Previta.Application.Security;

/// <summary>
/// Regra de autorização de um pedido, separada do caso de uso (SRP) e avaliada antes da validação, para que
/// quem não tem acesso não receba detalhes de validação. Todos os autorizadores do pedido têm de permitir.
/// O acesso a um recurso concreto (ABAC por empresa) continua no handler, que é quem o carrega.
/// </summary>
public interface IAuthorizer<in TRequest>
{
    Task<AccessDecision> AuthorizeAsync(TRequest request, CancellationToken cancellationToken);
}

/// <summary>Autoriza pedidos que exigem uma permissão no tenant activo.</summary>
public abstract class TenantPermissionAuthorizer<TRequest>(AccessControl access, string permission) : IAuthorizer<TRequest>
{
    public Task<AccessDecision> AuthorizeAsync(TRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(access.CanInTenant(permission));
}
