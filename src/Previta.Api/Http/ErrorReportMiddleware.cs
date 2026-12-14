using Microsoft.IdentityModel.JsonWebTokens;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Support.RecordError;

namespace Previta.Api.Http;

/// <summary>
/// Regista cada resposta de erro (ProblemDetails) com a referência mostrada ao utilizador, para o administrador da
/// organização a encontrar e dar assistência. Fica antes do tratador de excepções, para apanhar também os 500.
/// O caso de uso decide a organização e o utilizador; erros que não se ligam a nenhum não são guardados.
/// </summary>
internal sealed partial class ErrorReportMiddleware(RequestDelegate next, ILogger<ErrorReportMiddleware> logger)
{
    public const string ProblemItemKey = "Previta.Problem";

    public async Task InvokeAsync(HttpContext http, ISender sender)
    {
        await next(http);

        if (http.Response.StatusCode < StatusCodes.Status400BadRequest
            || !http.Items.TryGetValue(ProblemItemKey, out var item)
            || item is not ProblemSummary problem)
        {
            return;
        }

        try
        {
            var command = new RecordErrorCommand(
                problem.Reference,
                http.Response.StatusCode,
                problem.Code,
                problem.Message,
                http.Request.Method,
                http.Request.Path.HasValue ? http.Request.Path.Value! : "/",
                ClaimedUser(http));

            // O pedido já terminou: não usar RequestAborted, para não perder o registo se o cliente fechar a ligação.
            await sender.SendAsync(command, CancellationToken.None);
        }
#pragma warning disable CA1031 // O registo para suporte nunca pode transformar um erro noutro.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogWriteFailed(logger, ex, problem.Reference);
        }
    }

    /// <summary>Utilizador do token, mesmo quando a resolução do tenant falhou (ex.: TENANT.NOT_MEMBER).</summary>
    private static Guid? ClaimedUser(HttpContext http) =>
        Guid.TryParse(http.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var id) ? id : null;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Não foi possível registar o erro {Reference} para suporte.")]
    private static partial void LogWriteFailed(ILogger logger, Exception exception, string reference);
}

/// <summary>O que o cliente recebeu: referência (traceId), código estável e mensagem.</summary>
internal sealed record ProblemSummary(string Reference, string Code, string Message);
