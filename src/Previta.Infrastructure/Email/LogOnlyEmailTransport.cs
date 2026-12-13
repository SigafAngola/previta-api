using Microsoft.Extensions.Logging;

namespace Previta.Infrastructure.Email;

/// <summary>
/// Usado quando não há SMTP configurado: não envia nada e regista só o tipo de email e o destinatário mascarado.
/// O conteúdo (que pode ter códigos OTP) nunca vai para o log.
/// </summary>
internal sealed partial class LogOnlyEmailTransport(ILogger<LogOnlyEmailTransport> logger) : IEmailTransport
{
    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        var recipient = EmailMasking.Mask(message.To);
        LogSkipped(logger, message.Category, recipient);
        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Email {Category} para {Recipient} não enviado: SMTP não configurado (Email:Smtp:Host).")]
    private static partial void LogSkipped(ILogger logger, string category, string recipient);
}

internal static class EmailMasking
{
    /// <summary>carlos@exemplo.ao fica c***@exemplo.ao.</summary>
    public static string Mask(string email)
    {
        var at = email.IndexOf('@', StringComparison.Ordinal);
        return at <= 0 ? "***" : string.Concat(email.AsSpan(0, 1), "***", email.AsSpan(at));
    }
}
