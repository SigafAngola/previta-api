namespace Previta.Application.Reports.Ports;

/// <summary>Envio de um relatório por email, com o CSV em anexo.</summary>
public interface IReportEmails
{
    Task SendReportAsync(ReportEmail email, CancellationToken cancellationToken);
}

/// <summary>
/// Um relatório para um destinatário. <paramref name="SenderName"/> e <paramref name="OrganizationName"/> dizem quem
/// o enviou; <paramref name="Message"/> é a nota opcional de quem envia.
/// </summary>
public sealed record ReportEmail(
    string To,
    string? ToName,
    string ReportTitle,
    string RowsLabel,
    string? CompanyName,
    string SenderName,
    string OrganizationName,
    string? Message,
    ReportFile Attachment);
