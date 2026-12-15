using FluentValidation;
using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Reports.Ports;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Reports.SendReport;

/// <summary>Que relatório enviar.</summary>
public enum ReportKind
{
    /// <summary>Exames realizados e marcados (filtros: empresa, período e estado).</summary>
    Exams,

    /// <summary>Mapa de aptidão para a IGT (filtro: empresa).</summary>
    AptitudeMap,
}

/// <summary>Para onde enviar.</summary>
public enum ReportRecipient
{
    /// <summary>O email de quem envia.</summary>
    Me,

    /// <summary>O email de contacto da empresa escolhida (o cliente).</summary>
    Company,

    /// <summary>Emails indicados por quem envia (até <see cref="SendReportCommand.MaxEmails"/>).</summary>
    Custom,
}

/// <summary>
/// Envia um relatório por email, com o CSV em anexo, em vez de o descarregar. Mesmos filtros, âmbito e conteúdo da
/// exportação (aptidão, restrições e validade; nunca resultados clínicos). Cada envio fica auditado com os destinatários.
/// </summary>
public sealed record SendReportCommand(
    string? Report,
    Guid? CompanyId,
    DateOnly? From,
    DateOnly? To,
    string? Status,
    string? Recipient,
    IReadOnlyList<string>? Emails,
    string? Message) : ICommand<SendReportResult>, IAuditedRequest
{
    public const string AuditAction = "reports.send";
    public const int MaxEmails = 5;
    public const int MessageMaxLength = 1000;

    string IAuditedRequest.AuditAction => AuditAction;
}

/// <summary>Para quem foi o relatório e quantas linhas levou.</summary>
public sealed record SendReportResult(IReadOnlyList<string> SentTo, int Rows);

internal sealed class SendReportCommandValidator : AbstractValidator<SendReportCommand>
{
    public SendReportCommandValidator()
    {
        RuleFor(c => c.Report).NotEmpty().WithMessage("Escolha o relatório.")
            .IsEnumName(typeof(ReportKind), caseSensitive: false).WithMessage("Relatório inválido.");
        RuleFor(c => c.Recipient).NotEmpty().WithMessage("Escolha para quem enviar.")
            .IsEnumName(typeof(ReportRecipient), caseSensitive: false).WithMessage("Destinatário inválido.");
        RuleFor(c => c.Emails)
            .Must(e => e is { Count: > 0 and <= SendReportCommand.MaxEmails })
            .WithMessage($"Indique entre 1 e {SendReportCommand.MaxEmails} emails.")
            .When(c => string.Equals(c.Recipient, nameof(ReportRecipient.Custom), StringComparison.OrdinalIgnoreCase));
        RuleFor(c => c.CompanyId).NotNull().WithMessage("Escolha a empresa para enviar ao email dela.")
            .When(c => string.Equals(c.Recipient, nameof(ReportRecipient.Company), StringComparison.OrdinalIgnoreCase));
        RuleFor(c => c.Message).MaximumLength(SendReportCommand.MessageMaxLength)
            .WithMessage($"A mensagem tem no máximo {SendReportCommand.MessageMaxLength} caracteres.");
    }
}

internal sealed class SendReportCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<SendReportCommand>(access, Permissions.ClinicalExamsRead);

internal sealed class SendReportCommandHandler(
    ReportBuilder reports,
    ITenantContext context,
    IUserRepository users,
    ICompanyRepository companies,
    ITenantRepository tenants,
    IReportEmails emails,
    IAuditWriter audit) : ICommandHandler<SendReportCommand, SendReportResult>
{
    private sealed record Recipient(string Email, string? Name);

    public async Task<UseCaseResult<SendReportResult>> HandleAsync(SendReportCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (context.TenantId is not { } tenantId || context.UserId is not { } userId)
        {
            return AccessErrors.TenantRequired;
        }

        var sender = await users.GetByIdAsync(userId, cancellationToken);
        if (sender is null)
        {
            return AccessErrors.Unauthenticated;
        }

        // A empresa (filtro e, se for o caso, destinatário) passa pelo âmbito no ReportBuilder; aqui só se lê o nome e o email.
        var report = Enum.Parse<ReportKind>(request.Report!, ignoreCase: true);
        var built = report == ReportKind.Exams
            ? await reports.ExamsAsync(request.CompanyId, request.From, request.To, request.Status, cancellationToken)
            : await reports.AptitudeMapAsync(request.CompanyId, cancellationToken);
        if (built.Error is { } error)
        {
            return error;
        }

        var company = request.CompanyId is { } companyId ? await companies.GetAsync(companyId, cancellationToken) : null;
        if (request.CompanyId is not null && company is null)
        {
            return CompanyErrors.NotFound;
        }

        var recipients = Enum.Parse<ReportRecipient>(request.Recipient!, ignoreCase: true) switch
        {
            ReportRecipient.Me => [new Recipient(sender.Email.Value, sender.DisplayName)],
            ReportRecipient.Company => string.IsNullOrWhiteSpace(company!.Email) ? null : [new Recipient(company.Email, company.Name)],
            _ => CustomRecipients(request.Emails!),
        };
        if (recipients is null)
        {
            return request.Recipient!.Equals(nameof(ReportRecipient.Company), StringComparison.OrdinalIgnoreCase)
                ? ReportErrors.CompanyEmailMissing
                : ReportErrors.EmailInvalid;
        }

        var organization = (await tenants.GetByIdAsync(tenantId, cancellationToken))?.Name ?? string.Empty;
        foreach (var recipient in recipients)
        {
            await emails.SendReportAsync(
                new ReportEmail(
                    recipient.Email, recipient.Name, built.Value.Title, built.Value.RowsLabel, company?.Name,
                    sender.DisplayName, organization, string.IsNullOrWhiteSpace(request.Message) ? null : request.Message.Trim(), built.Value.File),
                cancellationToken);
        }

        var sentTo = recipients.Select(r => r.Email).ToList();
        await audit.WriteAsync(
            new AuditEntry(SendReportCommand.AuditAction, AuditOutcomes.Success, tenantId, userId, "company", request.CompanyId,
                $"{built.Value.File.FileName} ({built.Value.RowsLabel}) para {string.Join(", ", sentTo)}"),
            cancellationToken);
        return UseCaseResult<SendReportResult>.Success(new SendReportResult(sentTo, built.Value.Rows));
    }

    /// <summary>Emails válidos e sem repetidos; null se algum for inválido.</summary>
    private static List<Recipient>? CustomRecipients(IReadOnlyList<string> values)
    {
        var result = new List<Recipient>();
        foreach (var value in values)
        {
            var address = EmailAddress.Create(value);
            if (address.IsFailure)
            {
                return null;
            }

            if (result.All(r => !string.Equals(r.Email, address.Value.Value, StringComparison.OrdinalIgnoreCase)))
            {
                result.Add(new Recipient(address.Value.Value, null));
            }
        }

        return result;
    }
}
