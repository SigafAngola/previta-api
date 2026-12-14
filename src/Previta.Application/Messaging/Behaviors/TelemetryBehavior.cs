using System.Diagnostics;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;

namespace Previta.Application.Messaging.Behaviors;

/// <summary>
/// Span e métrica de duração por caso de uso. Só etiquetas de cardinalidade baixa (nome do pedido e tipo de
/// resultado); nunca o conteúdo do pedido, que pode ter dados pessoais.
/// </summary>
internal sealed class TelemetryBehavior<TRequest, TResult> : IPipelineBehavior<TRequest, TResult>
    where TRequest : IRequest<TResult>
{
    private static readonly string UseCase = typeof(TRequest).Name;

    public async Task<UseCaseResult<TResult>> HandleAsync(TRequest request, Func<Task<UseCaseResult<TResult>>> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        using var activity = ApplicationTelemetry.ActivitySource.StartActivity(UseCase);
        var started = Stopwatch.GetTimestamp();
        var outcome = "exception";
        try
        {
            var result = await next();
            outcome = result.IsSuccess ? "success" : result.Error!.Type.ToString().ToLowerInvariant();
            if (!result.IsSuccess)
            {
                activity?.SetTag("previta.error_code", result.Error!.Code);
            }

            return result;
        }
        finally
        {
            activity?.SetTag("previta.outcome", outcome);
            ApplicationTelemetry.UseCaseDuration.Record(
                Stopwatch.GetElapsedTime(started).TotalSeconds,
                new KeyValuePair<string, object?>("use_case", UseCase),
                new KeyValuePair<string, object?>("outcome", outcome));
        }
    }
}
