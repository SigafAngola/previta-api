using FluentValidation;
using FluentValidation.Results;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Messaging.Behaviors;

/// <summary>
/// Validação de entrada (FluentValidation) depois da autorização e antes do handler. Erros saem por campo
/// (<c>errors</c> no ProblemDetails). Regras de negócio continuam nos agregados.
/// </summary>
internal sealed class ValidationBehavior<TRequest, TResult>(IEnumerable<IValidator<TRequest>> validators) : IPipelineBehavior<TRequest, TResult>
    where TRequest : IRequest<TResult>
{
    public async Task<UseCaseResult<TResult>> HandleAsync(TRequest request, Func<Task<UseCaseResult<TResult>>> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        var failures = new List<ValidationFailure>();
        foreach (var validator in validators)
        {
            var result = await validator.ValidateAsync(new ValidationContext<TRequest>(request), cancellationToken);
            failures.AddRange(result.Errors);
        }

        return failures.Count == 0
            ? await next()
            : UseCaseResult<TResult>.Invalid(new ValidationResult(failures).ToError());
    }
}
