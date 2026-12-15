using Microsoft.EntityFrameworkCore;
using Previta.Application.Common;
using Previta.Application.Organization.Workers;
using Previta.Application.Organization.Workers.Ports;
using Previta.Domain.Organization.Workers;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>
/// Consultas sujeitas ao filtro global de tenant e às políticas RLS de <c>org.workers</c> e <c>org.companies</c>.
/// </summary>
internal sealed class WorkerRepository(PrevitaDbContext db) : IWorkerRepository
{
    public Task<Worker?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Workers.FirstOrDefaultAsync(w => w.Id == id, cancellationToken);

    public Task<WorkerDto?> GetViewAsync(Guid id, CancellationToken cancellationToken) =>
        Views().Where(v => v.Id == id).Select(v => v.Dto).FirstOrDefaultAsync(cancellationToken);

    public Task<PagedResult<WorkerDto>> ListAsync(WorkerListQuery query, IReadOnlyList<Guid> restrictTo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(restrictTo);

        var rows = Views();
        if (restrictTo.Count > 0)
        {
            var scope = restrictTo.ToList();
            rows = rows.Where(v => scope.Contains(v.CompanyId));
        }

        if (query.CompanyId is { } companyId)
        {
            rows = rows.Where(v => v.CompanyId == companyId);
        }

        if (query.Status is { } status)
        {
            rows = rows.Where(v => v.Status == status);
        }

        var fullName = query.FullName?.Trim();
        if (!string.IsNullOrWhiteSpace(fullName))
        {
            var pattern = QueryableExtensions.ContainsPattern(fullName);
            rows = rows.Where(v => EF.Functions.ILike(v.FullName, pattern));
        }

        var documentNumber = query.DocumentNumber?.Trim();
        if (!string.IsNullOrWhiteSpace(documentNumber))
        {
            var pattern = QueryableExtensions.ContainsPattern(documentNumber);
            rows = rows.Where(v => v.DocumentNumber != null && EF.Functions.ILike(v.DocumentNumber, pattern));
        }

        var employeeNumber = query.EmployeeNumber?.Trim();
        if (!string.IsNullOrWhiteSpace(employeeNumber))
        {
            var pattern = QueryableExtensions.ContainsPattern(employeeNumber);
            rows = rows.Where(v => v.EmployeeNumber != null && EF.Functions.ILike(v.EmployeeNumber, pattern));
        }

        var jobTitle = query.JobTitle?.Trim();
        if (!string.IsNullOrWhiteSpace(jobTitle))
        {
            var pattern = QueryableExtensions.ContainsPattern(jobTitle);
            rows = rows.Where(v => v.JobTitle != null && EF.Functions.ILike(v.JobTitle, pattern));
        }

        if (query.CreatedDate is { } createdDate)
        {
            var start = new DateTimeOffset(createdDate.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(1)).ToUniversalTime();
            var end = start.AddDays(1);
            rows = rows.Where(v => v.CreatedAt >= start && v.CreatedAt < end);
        }

        if (query.Page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            rows = rows.Where(v => EF.Functions.ILike(v.FullName, pattern)
                || (v.DocumentNumber != null && EF.Functions.ILike(v.DocumentNumber, pattern))
                || (v.JobTitle != null && EF.Functions.ILike(v.JobTitle, pattern))
                || (v.EmployeeNumber != null && EF.Functions.ILike(v.EmployeeNumber, pattern)));
        }

        var descending = query.Page.Sort.Descending;
        var sorted = query.Page.Sort.Field switch
        {
            WorkerSorting.DocumentNumber => descending ? rows.OrderByDescending(v => v.DocumentNumber) : rows.OrderBy(v => v.DocumentNumber),
            WorkerSorting.CreatedAt => descending ? rows.OrderByDescending(v => v.CreatedAt) : rows.OrderBy(v => v.CreatedAt),
            _ => descending ? rows.OrderByDescending(v => v.FullName) : rows.OrderBy(v => v.FullName),
        };

        return sorted.ThenBy(v => v.Id).Select(v => v.Dto).ToPagedAsync(query.Page, cancellationToken);
    }

    public Task<bool> DocumentNumberExistsAsync(string documentNumber, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Workers.AnyAsync(w => w.DocumentNumber == documentNumber && (exceptId == null || w.Id != exceptId), cancellationToken);

    public Task<bool> EmployeeNumberExistsAsync(Guid companyId, string employeeNumber, Guid? exceptId, CancellationToken cancellationToken) =>
        db.Workers.AnyAsync(w => w.CompanyId == companyId && w.EmployeeNumber == employeeNumber && (exceptId == null || w.Id != exceptId), cancellationToken);

    public void Add(Worker worker) => db.Workers.Add(worker);

    private IQueryable<WorkerRow> Views() =>
        from w in db.Workers.AsNoTracking()
        join c in db.Companies.AsNoTracking() on w.CompanyId equals c.Id
        select new WorkerRow
        {
            Id = w.Id,
            CompanyId = w.CompanyId,
            FullName = w.FullName,
            DocumentNumber = w.DocumentNumber,
            JobTitle = w.JobTitle,
            Status = w.Status,
            CreatedAt = w.CreatedAt,
            EmployeeNumber = w.EmployeeNumber,
            Dto = new WorkerDto(
                w.Id,
                w.CompanyId,
                c.Name,
                w.FullName,
                w.DocumentNumber,
                w.JobTitle,
                w.Gender == Gender.Male ? nameof(Gender.Male) : w.Gender == Gender.Female ? nameof(Gender.Female) : null,
                w.BirthDate,
                w.Address,
                w.Phone,
                w.Email,
                w.EmployeeNumber,
                w.Status.ToString(),
                w.CreatedAt,
                w.Version),
        };

    private sealed class WorkerRow
    {
        public Guid Id { get; init; }

        public Guid CompanyId { get; init; }

        public required string FullName { get; init; }

        public string? DocumentNumber { get; init; }

        public string? JobTitle { get; init; }

        public string? EmployeeNumber { get; init; }

        public WorkerStatus Status { get; init; }

        public DateTimeOffset CreatedAt { get; init; }

        public required WorkerDto Dto { get; init; }
    }
}
