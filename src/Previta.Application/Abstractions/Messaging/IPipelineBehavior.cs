using Previta.Application.Common;

namespace Previta.Application.Abstractions.Messaging;

/// <summary>
/// Passo transversal à volta de um caso de uso (telemetria, autorização, validação). Pode responder sem chamar
/// <paramref name="next"/>, por exemplo quando a autorização falha. A ordem é a do registo: o primeiro registado
/// é o mais exterior.
/// </summary>
public interface IPipelineBehavior<in TRequest, TResult>
    where TRequest : IRequest<TResult>
{
    Task<UseCaseResult<TResult>> HandleAsync(TRequest request, Func<Task<UseCaseResult<TResult>>> next, CancellationToken cancellationToken);
}
