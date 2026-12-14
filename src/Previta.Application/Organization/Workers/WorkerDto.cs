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
    string Status,
    DateTimeOffset CreatedAt,
    long Version)
{
    public static WorkerDto From(Worker worker, Company company)
    {
        ArgumentNullException.ThrowIfNull(worker);
        ArgumentNullException.ThrowIfNull(company);
        return new(worker.Id, worker.CompanyId, company.Name, worker.FullName, worker.DocumentNumber, worker.JobTitle, worker.Status.ToString(), worker.CreatedAt, worker.Version);
    }
}
