namespace Previta.Infrastructure.Email;

/// <summary>
/// Email pronto a enviar. <paramref name="Category"/> identifica o tipo nos logs, sem expor o conteúdo.
/// <paramref name="Attachments"/>: ficheiros em anexo (ex.: o CSV de um relatório).
/// </summary>
internal sealed record EmailMessage(
    string To, string? ToName, string Subject, string HtmlBody, string TextBody, string Category, IReadOnlyList<EmailAttachment>? Attachments = null);

/// <summary>Ficheiro em anexo.</summary>
internal sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

internal interface IEmailTransport
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
