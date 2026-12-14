using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;

namespace Previta.Application.Organization.Companies.CreateCompany;

/// <summary>
/// Registar uma empresa cliente no tenant activo. Sem TenantId: vem sempre do contexto (sem mass assignment).
/// <c>EmployeeLimit</c> é o número de colaboradores contratado; depois só a equipa PREVITA o aumenta.
/// </summary>
public sealed record CreateCompanyCommand(
    string? Name,
    string? TaxNumber,
    string? Email,
    string? Phone,
    string? Address,
    string? ContactName,
    int? EmployeeLimit,
    byte[]? Logo) : ICommand<CompanyDto>, IAuditedRequest
{
    public const string AuditAction = "org.company_create";

    string IAuditedRequest.AuditAction => AuditAction;
}
