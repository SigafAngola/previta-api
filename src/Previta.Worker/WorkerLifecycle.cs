namespace Previta.Worker;

/// <summary>
/// Regista o arranque e a paragem do Worker.
/// </summary>
internal sealed partial class WorkerLifecycle(ILogger<WorkerLifecycle> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        LogStarted(logger);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        LogStopped(logger);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "previta-worker iniciado")]
    private static partial void LogStarted(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "previta-worker parado")]
    private static partial void LogStopped(ILogger logger);
}
