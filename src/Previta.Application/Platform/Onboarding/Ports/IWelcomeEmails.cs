namespace Previta.Application.Platform.Onboarding.Ports;

/// <summary>
/// Emails de boas-vindas. A implementação põe o email na fila e nunca lança excepção para o caso de uso:
/// uma falha de envio não desfaz o registo. Nunca recebe passwords nem tokens.
/// </summary>
public interface IWelcomeEmails
{
    Task SendCompanyWelcomeAsync(CompanyWelcomeEmail email, CancellationToken cancellationToken);

    Task SendUserWelcomeAsync(UserWelcomeEmail email, CancellationToken cancellationToken);
}

/// <summary>
/// Boas-vindas à empresa quando a licença a activa (vai para o email de contacto da empresa).
/// Só leva o limite de colaboradores e o período da licença: nunca valores nem dados de facturação.
/// </summary>
public sealed record CompanyWelcomeEmail(
    string To,
    string ContactName,
    string CompanyName,
    string TaxNumber,
    int? EmployeeLimit,
    DateOnly LicenseValidFrom,
    DateOnly LicenseValidUntil);

/// <summary>Boas-vindas a um utilizador acabado de criar ou adicionado a mais um tenant.</summary>
public sealed record UserWelcomeEmail(
    string To,
    string DisplayName,
    string TenantName,
    IReadOnlyList<string> Roles,
    bool IsNewAccount);
