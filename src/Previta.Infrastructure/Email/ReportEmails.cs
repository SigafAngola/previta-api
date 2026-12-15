using System.Net;
using Previta.Application.Reports.Ports;

namespace Previta.Infrastructure.Email;

/// <summary>Relatórios enviados por email, com o CSV em anexo, pela mesma fila e layout dos outros emails.</summary>
internal sealed class ReportEmails(EmailQueue queue, EmailTemplateRenderer renderer, EmailOptions options, TimeProvider clock) : IReportEmails
{
    public Task SendReportAsync(ReportEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);

        var about = email.CompanyName is { Length: > 0 } company ? $" de {company}" : string.Empty;
        var subject = $"{email.ReportTitle}{about}";
        var message = email.Message is { Length: > 0 } note ? note : null;
        var (html, text) = renderer.Render(
            "report",
            subject,
            $"{email.SenderName} enviou-lhe o relatório {email.ReportTitle}{about}.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["productName"] = options.ProductName,
                ["reportTitle"] = email.ReportTitle,
                ["greetingName"] = email.ToName is { Length: > 0 } name ? $", {name}" : string.Empty,
                ["senderName"] = email.SenderName,
                ["organizationName"] = email.OrganizationName,
                ["companyText"] = about,
                ["fileName"] = email.Attachment.FileName,
                ["rowsLabel"] = email.RowsLabel,
                ["messageHtml"] = message is null
                    ? string.Empty
                    : $"""<p style="margin:0 0 16px 0;padding:12px 16px;background-color:#f8fafc;border-radius:6px;white-space:pre-line;"><strong>Mensagem:</strong><br>{WebUtility.HtmlEncode(message)}</p>""",
                ["messageText"] = message is null ? string.Empty : $"\nMensagem:\n{message}\n",
            },
            new EmailLayoutValues(options.ProductName, options.AppUrl, options.SupportEmail, clock.GetUtcNow().Year));

        var attachment = new EmailAttachment(email.Attachment.FileName, email.Attachment.ContentType, email.Attachment.Content);
        queue.Enqueue(new EmailMessage(email.To, email.ToName, subject, html, text, "report", [attachment]));
        return Task.CompletedTask;
    }
}
