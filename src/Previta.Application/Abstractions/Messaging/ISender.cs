using Previta.Application.Common;

namespace Previta.Application.Abstractions.Messaging;

/// <summary>
/// Mediador: o único ponto por onde os adaptadores de entrada (endpoints HTTP, jobs do Worker) invocam casos de uso.
/// Encaminha o pedido para o seu handler através do pipeline de behaviors.
/// </summary>
public interface ISender
{
    Task<UseCaseResult<TResult>> SendAsync<TResult>(IRequest<TResult> request, CancellationToken cancellationToken);
}
