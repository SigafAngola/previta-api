using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Previta.Api.Http;

/// <summary>
/// Garante um correlation ID por pedido: aceita o do cliente só se for seguro (sem injecção em logs),
/// devolve-o no header de resposta e coloca-o no âmbito dos logs.
/// </summary>
internal sealed partial class CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var incoming = context.Request.Headers[HeaderName].ToString();
        var correlationId = IsSafe(incoming)
            ? incoming
            : Activity.Current?.TraceId.ToString() ?? Guid.CreateVersion7().ToString("N");

        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (logger.BeginScope(new Dictionary<string, object> { [ItemKey] = correlationId }))
        {
            await next(context);
        }
    }

    internal static bool IsSafe(string value) =>
        !string.IsNullOrEmpty(value) && value.Length <= 64 && SafePattern().IsMatch(value);

    [GeneratedRegex("^[A-Za-z0-9._-]+$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 50)]
    private static partial Regex SafePattern();
}
