using System.Globalization;
using System.Net;
using Previta.Application.Platform.Onboarding;
using Previta.Domain.Identity;

namespace Previta.Infrastructure.Email;

/// <summary>Emails de boas-vindas (empresa registada e utilizador), com o mesmo layout e fila dos emails de identidade.</summary>
internal sealed class WelcomeEmails(EmailQueue queue, EmailTemplateRenderer renderer, EmailOptions options, TimeProvider clock) : IWelcomeEmails
{
    // Kwanza no formato angolano: 200 000,00 Kz (sem depender de dados de cultura: InvariantGlobalization).
    private static readonly NumberFormatInfo Kwanza = new() { NumberGroupSeparator = " ", NumberDecimalSeparator = ",", NumberGroupSizes = [3] };

    private static readonly Dictionary<string, string> RoleNames = new(StringComparer.Ordinal)
    {
        [Roles.TenantAdmin] = "Administrador",
        [Roles.CompanyAdmin] = "Administrador da empresa",
        [Roles.HrManager] = "Recursos humanos",
        [Roles.OccupationalDoctor] = "Médico do trabalho",
        [Roles.Nurse] = "Enfermeiro(a)",
        [Roles.OccupationalTechnician] = "Técnico de SHST",
        [Roles.Receptionist] = "Recepção",
        [Roles.LaboratoryTechnician] = "Técnico de laboratório",
        [Roles.Employee] = "Colaborador",
        [Roles.Auditor] = "Auditor",
    };

    public Task SendCompanyWelcomeAsync(CompanyWelcomeEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);

        var subject = $"Bem-vinda ao {options.ProductName}: {email.CompanyName} está registada";
        var (html, text) = renderer.Render(
            "company-welcome",
            subject,
            $"Adesão válida até {Date(email.PeriodEnd)} para {email.EmployeeLimit} colaboradores.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["productName"] = options.ProductName,
                ["companyName"] = email.CompanyName,
                ["contactName"] = email.ContactName,
                ["taxNumber"] = email.TaxNumber,
                ["employeeLimit"] = email.EmployeeLimit.ToString("#,0", Kwanza),
                ["periodStart"] = Date(email.PeriodStart),
                ["periodEnd"] = Date(email.PeriodEnd),
                ["adhesionFee"] = FormatMoney(email.AnnualAdhesionFee, email.Currency),
                ["pricePerEmployee"] = FormatMoney(email.PricePerEmployee, email.Currency),
                ["employeesAmount"] = FormatMoney(email.EmployeeLimit * email.PricePerEmployee, email.Currency),
                ["totalAmount"] = FormatMoney(email.TotalAmount, email.Currency),
                ["buttonHtml"] = ButtonHtml("Entrar no " + options.ProductName),
                ["appLinkText"] = AppLinkText(),
            },
            Layout());

        queue.Enqueue(new EmailMessage(email.To, email.ContactName, subject, html, text, "company_welcome"));
        return Task.CompletedTask;
    }

    public Task SendUserWelcomeAsync(UserWelcomeEmail email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);

        var subject = email.IsNewAccount
            ? $"Bem-vindo(a) ao {options.ProductName}: a sua conta está pronta"
            : $"Tem acesso a {email.TenantName} no {options.ProductName}";
        var intro = email.IsNewAccount
            ? $"Foi criada a sua conta no {options.ProductName} para trabalhar com {email.TenantName}."
            : $"A sua conta {options.ProductName} passou a ter acesso a {email.TenantName}. Escolha esta organização depois de entrar.";
        var password = email.IsNewAccount
            ? "Entre com o seu email e a password inicial que o administrador lhe comunicou (por segurança, nunca a enviamos por email). Se não a recebeu, use \"Esqueci-me da password\" no ecrã de entrada para definir uma nova."
            : "Entre com o email e a password que já usa. Se não se lembra dela, use \"Esqueci-me da password\" no ecrã de entrada.";

        var (html, text) = renderer.Render(
            "user-welcome",
            subject,
            intro,
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["productName"] = options.ProductName,
                ["displayName"] = email.DisplayName,
                ["introText"] = intro,
                ["tenantName"] = email.TenantName,
                ["email"] = email.To,
                ["roles"] = string.Join(", ", email.Roles.Select(r => RoleNames.TryGetValue(r, out var name) ? name : r)),
                ["passwordText"] = password,
                ["buttonHtml"] = ButtonHtml("Entrar no " + options.ProductName),
                ["appLinkText"] = AppLinkText(),
            },
            Layout());

        queue.Enqueue(new EmailMessage(email.To, email.DisplayName, subject, html, text, "user_welcome"));
        return Task.CompletedTask;
    }

    internal static string FormatMoney(decimal amount, string currency) =>
        currency == "AOA"
            ? amount.ToString("#,0.00", Kwanza) + " Kz"
            : amount.ToString("#,0.00", Kwanza) + " " + currency;

    private static string Date(DateOnly date) => date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private Uri? AppUri() =>
        Uri.TryCreate(options.AppUrl, UriKind.Absolute, out var app) && app.Scheme is "https" or "http" ? app : null;

    /// <summary>Botão para o frontend; vazio se <c>Email:AppUrl</c> não estiver configurado.</summary>
    private string ButtonHtml(string label)
    {
        if (AppUri() is not { } app)
        {
            return string.Empty;
        }

        var url = WebUtility.HtmlEncode(app.ToString());
        return $"""
            <table role="presentation" cellpadding="0" cellspacing="0" border="0" style="margin:8px 0;">
              <tr>
                <td style="background-color:#0f766e;border-radius:8px;">
                  <a href="{url}" style="display:inline-block;padding:12px 28px;font-size:15px;font-weight:600;color:#ffffff;text-decoration:none;">{WebUtility.HtmlEncode(label)}</a>
                </td>
              </tr>
            </table>
            """;
    }

    private string AppLinkText() => AppUri() is { } app ? $"\nEntrar: {app}\n" : string.Empty;

    private EmailLayoutValues Layout() =>
        new(options.ProductName, options.AppUrl, options.SupportEmail, clock.GetUtcNow().Year);
}
