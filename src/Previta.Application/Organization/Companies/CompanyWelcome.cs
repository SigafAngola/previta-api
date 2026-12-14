using Previta.Application.Platform.Onboarding.Ports;
using Previta.Domain.Billing;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Organization.Companies;

/// <summary>
/// Boas-vindas à empresa quando a primeira licença a activa: a empresa nasce inactiva e só a partir daí pode
/// trabalhar no sistema. O email diz o limite de colaboradores e o período da licença; nunca leva valores nem
/// dados de facturação (esses seguem pelos canais de cobrança).
/// </summary>
internal sealed class CompanyWelcome(IWelcomeEmails emails, CompanyEmployeeLimits limits)
{
    /// <summary>
    /// Primeira activação: nenhuma licença anterior da empresa chegou a estar activa (só pendentes ou rejeitadas).
    /// Renovações não repetem as boas-vindas.
    /// </summary>
    public static bool IsFirstActivation(IEnumerable<License> history, Guid activatedLicenseId) =>
        !history.Any(license => license.Id != activatedLicenseId
            && license.Status is LicenseStatus.Active or LicenseStatus.Expired or LicenseStatus.Superseded);

    /// <summary>Envia depois de gravado; uma falha de envio nunca desfaz a activação (a fila trata das tentativas).</summary>
    public async Task SendAsync(Company company, License license, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(license);
        if (string.IsNullOrWhiteSpace(company.Email) || license.ValidFrom is not { } from || license.ValidUntil is not { } until)
        {
            return;
        }

        var employeeLimit = await limits.ForAsync(company.Id, cancellationToken) ?? company.MaxWorkers;
        await emails.SendCompanyWelcomeAsync(
            new CompanyWelcomeEmail(
                company.Email,
                string.IsNullOrEmpty(company.ContactName) ? company.Name : company.ContactName,
                company.Name,
                company.TaxNumber.Value,
                employeeLimit,
                from,
                until),
            cancellationToken);
    }
}
