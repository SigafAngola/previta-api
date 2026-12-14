using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Domain.Organization.Companies;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>
/// Consultas sujeitas ao filtro global de tenant e às políticas RLS de <c>org.companies</c>.
/// </summary>
internal sealed class CompanyRepository(PrevitaDbContext db) : ICompanyRepository
{
    private static readonly Dictionary<string, Expression<Func<Company, object?>>> SortFields = new(StringComparer.Ordinal)
    {
        [CompanySorting.Name] = c => c.Name,
        [CompanySorting.TaxNumber] = c => c.TaxNumber,
        [CompanySorting.CreatedAt] = c => c.CreatedAt,
    };

    public Task<Company?> GetAsync(Guid id, CancellationToken cancellationToken) =>
        db.Companies.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);

    public Task<PagedResult<Company>> ListAsync(CompanyListQuery query, IReadOnlyList<Guid> restrictTo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(restrictTo);

        var companies = db.Companies.AsNoTracking();
        if (restrictTo.Count > 0)
        {
            var scope = restrictTo.ToList();
            companies = companies.Where(c => scope.Contains(c.Id));
        }

        if (query.Status is { } status)
        {
            companies = companies.Where(c => c.Status == status);
        }

        if (query.Page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            companies = companies.Where(c => EF.Functions.ILike(c.Name, pattern) || EF.Functions.ILike((string)(object)c.TaxNumber, pattern));
        }

        return companies.OrderBySpec(query.Page.Sort, SortFields, c => c.Id).ToPagedAsync(query.Page, cancellationToken);
    }

    public Task<bool> TaxNumberExistsAsync(TaxNumber taxNumber, CancellationToken cancellationToken) =>
        db.Companies.AnyAsync(c => c.TaxNumber == taxNumber, cancellationToken);

    public async Task<bool> AllExistInCurrentTenantAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var distinct = ids.Distinct().ToList();
        var found = await db.Companies.CountAsync(c => distinct.Contains(c.Id), cancellationToken);
        return found == distinct.Count;
    }

    public Task<CompanyLogo?> GetLogoAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.CompanyLogos.AsNoTracking().FirstOrDefaultAsync(l => l.CompanyId == companyId, cancellationToken);

    public void Add(Company company) => db.Companies.Add(company);

    public void AddLogo(CompanyLogo logo) => db.CompanyLogos.Add(logo);
}
