using Previta.Application.Common;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Organization.Companies.Ports;

/// <summary>
/// Porta de persistência do agregado Company. Todas as consultas são limitadas ao tenant activo
/// (filtro global do EF Core e RLS no PostgreSQL).
/// </summary>
public interface ICompanyRepository
{
    Task<Company?> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <param name="restrictTo">Âmbito de empresas da membership (ABAC); vazio = todas as do tenant.</param>
    Task<PagedResult<Company>> ListAsync(CompanyListQuery query, IReadOnlyList<Guid> restrictTo, CancellationToken cancellationToken);

    Task<bool> TaxNumberExistsAsync(TaxNumber taxNumber, CancellationToken cancellationToken);

    Task<bool> AllExistInCurrentTenantAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    Task<CompanyLogo?> GetLogoAsync(Guid companyId, CancellationToken cancellationToken);

    void Add(Company company);

    void AddLogo(CompanyLogo logo);
}

/// <summary>Filtros da listagem de empresas, além de paginação, ordenação e pesquisa (q = nome ou NIF).</summary>
public sealed record CompanyListQuery(PageRequest Page, CompanyStatus? Status);

public static class CompanySorting
{
    public const string Name = "name";
    public const string TaxNumber = "taxNumber";
    public const string CreatedAt = "createdAt";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { Name, TaxNumber, CreatedAt }, Name);
}
