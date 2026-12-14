using Previta.Application.Common;

namespace Previta.Application.Abstractions.Messaging;

/// <summary>
/// Caso de uso. Só contém a orquestração do domínio: autorização e validação de entrada correm antes,
/// no pipeline do mediador (<see cref="IPipelineBehavior{TRequest, TResult}"/>).
/// </summary>
public interface IRequestHandler<in TRequest, TResult>
    where TRequest : IRequest<TResult>
{
    Task<UseCaseResult<TResult>> HandleAsync(TRequest request, CancellationToken cancellationToken);
}

public interface ICommandHandler<in TCommand, TResult> : IRequestHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>;

public interface IQueryHandler<in TQuery, TResult> : IRequestHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>;
