using Previta.Domain.Organization.Companies;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers;

public sealed record WorkerDto(
    Guid Id,
    Guid CompanyId,
    string CompanyName,
    string FullName,
    string? DocumentNumber,
    string? JobTitle,
    string? Gender,
    DateOnly? BirthDate,
    string? Address,
    string? Phone,
    string? Email,
    string? EmployeeNumber,
    string Status,
    DateTimeOffset CreatedAt,
    long Version)
{
    public static WorkerDto From(Worker worker, Company company)
    {
        ArgumentNullException.ThrowIfNull(worker);
        ArgumentNullException.ThrowIfNull(company);
        return new(
            worker.Id,
            worker.CompanyId,
            company.Name,
            worker.FullName,
            worker.DocumentNumber,
            worker.JobTitle,
            worker.Gender?.ToString(),
            worker.BirthDate,
            worker.Address,
            worker.Phone,
            worker.Email,
            worker.EmployeeNumber,
            worker.Status.ToString(),
            worker.CreatedAt,
            worker.Version);
    }
}
