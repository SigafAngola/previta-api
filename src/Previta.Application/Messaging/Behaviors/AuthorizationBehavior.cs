using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;

namespace Previta.Application.Messaging.Behaviors;

/// <summary>
/// Autorização antes de qualquer outra coisa (validação incluída). Fail closed: um pedido que não declara
/// a sua política de acesso (autorizador, <see cref="IRequireAuthenticatedUser"/> ou <see cref="IAllowAnonymous"/>)
/// nunca chega ao handler. Recusas de pedidos <see cref="IAuditedRequest"/> ficam auditadas.
/// </summary>
internal sealed class AuthorizationBehavior<TRequest, TResult>(
    IEnumerable<IAuthorizer<TRequest>> authorizers,
    AccessControl access,
    ITenantContext context,
    IAuditWriter audit) : IPipelineBehavior<TRequest, TResult>
    where TRequest : IRequest<TResult>
{
    public async Task<UseCaseResult<TResult>> HandleAsync(TRequest request, Func<Task<UseCaseResult<TResult>>> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        if (request is IAllowAnonymous)
        {
            return await next();
        }

        var rules = authorizers.ToArray();
        if (rules.Length == 0 && request is not IRequireAuthenticatedUser)
        {
            throw new InvalidOperationException(
                $"O pedido {typeof(TRequest).Name} não declara política de acesso (IAuthorizer, IRequireAuthenticatedUser ou IAllowAnonymous).");
        }

        var decision = access.RequireAuthenticatedUser();
        for (var i = 0; decision.Allowed && i < rules.Length; i++)
        {
            decision = await rules[i].AuthorizeAsync(request, cancellationToken);
        }

        if (decision.Allowed)
        {
            return await next();
        }

        if (request is IAuditedRequest audited)
        {
            await audit.WriteAsync(
                new AuditEntry(audited.AuditAction, AuditOutcomes.Denied, context.TenantId, context.UserId, Reason: decision.Reason),
                cancellationToken);
        }

        return decision.ToError();
    }
}
