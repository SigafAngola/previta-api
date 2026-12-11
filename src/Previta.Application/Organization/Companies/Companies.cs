using FluentValidation;
using Previta.Application.Auditing;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;

namespace Previta.Application.Organization.Companies;

/// <summary>
/// Porta de persistência de empresas. Todas as consultas são limitadas ao tenant activo
/// (filtro global do EF Core e RLS no PostgreSQL).
/// </summary>
public interface ICompanyRepository
{
    Task<Company?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<PagedResult<Company>> ListAsync(CompanyListQuery query, IReadOnlyList<Guid> restrictTo, CancellationToken cancellationToken);

    Task<bool> TaxNumberExistsAsync(string taxNumber, CancellationToken cancellationToken);

    Task<bool> AllExistInCurrentTenantAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    void Add(Company company);
}

public sealed record CompanyDto(Guid Id, string Name, string TaxNumber, string Status, DateTimeOffset CreatedAt, long Version)
{
    public static CompanyDto From(Company c)
    {
        ArgumentNullException.ThrowIfNull(c);
        return new(c.Id, c.Name, c.TaxNumber, c.Status.ToString(), c.CreatedAt, c.Version);
    }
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

/// <summary>Pedido de criação: não tem TenantId, que vem sempre do contexto (sem mass assignment).</summary>
public sealed record CreateCompanyCommand(string? Name, string? TaxNumber);

public sealed class CreateCompanyValidator : AbstractValidator<CreateCompanyCommand>
{
    public CreateCompanyValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Company.NameMaxLength);
        RuleFor(c => c.TaxNumber).NotEmpty().MaximumLength(Company.TaxNumberMaxLength);
    }
}

public sealed class CompanyHandlers(
    IValidator<CreateCompanyCommand> validator,
    ITenantContext context,
    AccessControl access,
    ICompanyRepository companies,
    IAuditWriter audit,
    IUnitOfWork unitOfWork)
{
    public async Task<UseCaseResult<CompanyDto>> CreateAsync(CreateCompanyCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var decision = access.CanInTenant(Permissions.CompaniesManage);

        // Uma membership limitada a empresas concretas não cria empresas novas.
        if (decision.Allowed && context.CompanyScope.Count > 0)
        {
            decision = AccessDecision.Deny(Permissions.CompaniesManage, "membership com âmbito limitado");
        }

        if (!decision.Allowed)
        {
            await audit.WriteAsync(new AuditEntry("org.company_create", AuditOutcomes.Denied, context.TenantId, context.UserId, Reason: decision.Reason), cancellationToken);
            return AccessControl.ToError(decision, context);
        }

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<CompanyDto>.Invalid(validation.ToError());
        }

        var created = Company.Create(Guid.CreateVersion7(), context.TenantId!.Value, command.Name, command.TaxNumber);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (await companies.TaxNumberExistsAsync(created.Value.TaxNumber, cancellationToken))
        {
            return CompanyErrors.TaxNumberTaken;
        }

        companies.Add(created.Value);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return CompanyErrors.TaxNumberTaken;
        }

        await audit.WriteAsync(new AuditEntry("org.company_create", AuditOutcomes.Success, context.TenantId, context.UserId, "company", created.Value.Id), cancellationToken);
        return UseCaseResult<CompanyDto>.Success(CompanyDto.From(created.Value));
    }

    public async Task<UseCaseResult<CompanyDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var decision = access.CanInTenant(Permissions.CompaniesRead);
        if (!decision.Allowed)
        {
            return AccessControl.ToError(decision, context);
        }

        var company = await companies.GetAsync(id, cancellationToken);
        if (company is null || !access.CanAccessCompany(Permissions.CompaniesRead, company.TenantId, company.Id).Allowed)
        {
            return CompanyErrors.NotFound;
        }

        return UseCaseResult<CompanyDto>.Success(CompanyDto.From(company));
    }

    public async Task<UseCaseResult<PagedResult<CompanyDto>>> ListAsync(
        int? page, int? pageSize, string? sort, string? search, string? status, CancellationToken cancellationToken)
    {
        var decision = access.CanInTenant(Permissions.CompaniesRead);
        if (!decision.Allowed)
        {
            return AccessControl.ToError(decision, context);
        }

        var request = PageRequest.Create(page, pageSize, sort, search, CompanySorting.Options);
        if (request.IsFailure)
        {
            return request.Error;
        }

        var parsedStatus = FilterParsing.ParseEnum<CompanyStatus>(status, "status");
        if (parsedStatus.IsFailure)
        {
            return parsedStatus.Error;
        }

        // ABAC: memberships com âmbito só vêem as suas empresas.
        var result = await companies.ListAsync(new CompanyListQuery(request.Value, parsedStatus.Value), context.CompanyScope, cancellationToken);
        return UseCaseResult<PagedResult<CompanyDto>>.Success(result.Map(CompanyDto.From));
    }
}
