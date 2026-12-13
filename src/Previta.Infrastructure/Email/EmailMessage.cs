namespace Previta.Infrastructure.Email;

/// <summary>Email pronto a enviar. <paramref name="Category"/> identifica o tipo nos logs, sem expor o conteúdo.</summary>
internal sealed record EmailMessage(string To, string? ToName, string Subject, string HtmlBody, string TextBody, string Category);

internal interface IEmailTransport
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
