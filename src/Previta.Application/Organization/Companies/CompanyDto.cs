using Previta.Domain.Organization.Companies;

namespace Previta.Application.Organization.Companies;

/// <summary>
/// Empresa como o frontend a vê. <c>LogoUrl</c> é relativo à API e exige autenticação; <c>EmployeeLimit</c> vem da
/// adesão activa (nulo se a empresa ainda não tem adesão). <c>MaxWorkers</c> nulo = sem limite operacional;
/// <c>ActiveWorkers</c> = trabalhadores activos.
/// </summary>
public sealed record CompanyDto(
    Guid Id,
    string Name,
    string TaxNumber,
    string Email,
    string Phone,
    string Address,
    string ContactName,
    string? LogoUrl,
    int? EmployeeLimit,
    string Status,
    int? MaxWorkers,
    int ActiveWorkers,
    DateTimeOffset CreatedAt,
    long Version)
{
    public static CompanyDto From(Company company, int? employeeLimit = null)
    {
        ArgumentNullException.ThrowIfNull(company);
        return new(
            company.Id,
            company.Name,
            company.TaxNumber.Value,
            company.Email,
            company.Phone,
            company.Address,
            company.ContactName,
            company.HasLogo ? $"/api/v1/companies/{company.Id}/logo" : null,
            employeeLimit,
            company.Status.ToString(),
            company.MaxWorkers,
            company.ActiveWorkers,
            company.CreatedAt,
            company.Version);
    }
}

/// <summary>Logotipo de uma empresa, pronto a devolver por HTTP.</summary>
public sealed record CompanyLogoFile(string ContentType, byte[] Content);
