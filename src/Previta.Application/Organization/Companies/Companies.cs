using FluentValidation;
using Previta.Application.Auditing;
using Previta.Application.Common;
using Previta.Application.Platform.Billing;
using Previta.Application.Platform.Onboarding;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Billing;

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

    Task<CompanyLogo?> GetLogoAsync(Guid companyId, CancellationToken cancellationToken);

    void Add(Company company);

    void AddLogo(CompanyLogo logo);
}

/// <summary>
/// Empresa como o frontend a vê. <c>LogoUrl</c> é relativo à API e exige autenticação; <c>EmployeeLimit</c> vem da
/// adesão activa (nulo se a empresa ainda não tem adesão, ex.: empresas criadas antes desta regra).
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
    DateTimeOffset CreatedAt,
    long Version)
{
    public static CompanyDto From(Company c, int? employeeLimit)
    {
        ArgumentNullException.ThrowIfNull(c);
        return new(
            c.Id,
            c.Name,
            c.TaxNumber,
            c.Email,
            c.Phone,
            c.Address,
            c.ContactName,
            c.HasLogo ? $"/api/v1/companies/{c.Id}/logo" : null,
            employeeLimit,
            c.Status.ToString(),
            c.CreatedAt,
            c.Version);
    }
}

public sealed record CompanyLogoFile(string ContentType, byte[] Content);

/// <summary>Filtros da listagem de empresas, além de paginação, ordenação e pesquisa (q = nome ou NIF).</summary>
public sealed record CompanyListQuery(PageRequest Page, CompanyStatus? Status);

public static class CompanySorting
{
    public const string Name = "name";
    public const string TaxNumber = "taxNumber";
    public const string CreatedAt = "createdAt";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { Name, TaxNumber, CreatedAt }, Name);
}

/// <summary>
/// Pedido de registo: não tem TenantId, que vem sempre do contexto (sem mass assignment).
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
    byte[]? Logo);

public sealed class CreateCompanyValidator : AbstractValidator<CreateCompanyCommand>
{
    public CreateCompanyValidator()
    {
        RuleFor(c => c.Name).NotEmpty().MaximumLength(Company.NameMaxLength);
        RuleFor(c => c.TaxNumber).NotEmpty().MaximumLength(Company.TaxNumberMaxLength);
        RuleFor(c => c.Email).NotEmpty().MaximumLength(EmailAddress.MaxLength);
        RuleFor(c => c.Phone).NotEmpty().MaximumLength(Company.PhoneMaxLength);
        RuleFor(c => c.Address).MaximumLength(Company.AddressMaxLength);
        RuleFor(c => c.ContactName).MaximumLength(Company.ContactNameMaxLength);
        RuleFor(c => c.EmployeeLimit).NotNull().InclusiveBetween(1, Subscription.MaxEmployeeLimit);
        RuleFor(c => c.Logo).NotNull().WithMessage("O logotipo da empresa é obrigatório.")
            .Must(l => l is null || l.Length <= CompanyLogo.MaxBytes).WithMessage("O logotipo tem no máximo 1 MB.");
    }
}

public sealed class CompanyHandlers(
    IValidator<CreateCompanyCommand> validator,
    ITenantContext context,
    AccessControl access,
    ICompanyRepository companies,
    IBillingRepository billing,
    IWelcomeEmails emails,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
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

        var registration = new CompanyRegistration(command.Name, command.TaxNumber, command.Email, command.Phone, command.Address, command.ContactName);
        var created = Company.Register(Guid.CreateVersion7(), context.TenantId!.Value, registration);
        if (created.IsFailure)
        {
            return created.Error;
        }

        var company = created.Value;
        var logo = CompanyLogo.Create(company, command.Logo);
        if (logo.IsFailure)
        {
            return logo.Error;
        }

        var now = clock.GetUtcNow();
        var price = await billing.GetCurrentPriceAsync(now, cancellationToken);
        if (price is null)
        {
            return BillingErrors.PricingNotConfigured;
        }

        var subscription = Subscription.Start(Guid.CreateVersion7(), company.TenantId, company.Id, price, command.EmployeeLimit!.Value, DateOnly.FromDateTime(now.UtcDateTime));
        if (subscription.IsFailure)
        {
            return subscription.Error;
        }

        if (await companies.TaxNumberExistsAsync(company.TaxNumber, cancellationToken))
        {
            return CompanyErrors.TaxNumberTaken;
        }

        companies.Add(company);
        companies.AddLogo(logo.Value);
        billing.AddSubscription(subscription.Value);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return CompanyErrors.TaxNumberTaken;
        }

        await audit.WriteAsync(new AuditEntry("org.company_create", AuditOutcomes.Success, context.TenantId, context.UserId, "company", company.Id), cancellationToken);

        var s = subscription.Value;
        await emails.SendCompanyWelcomeAsync(
            new CompanyWelcomeEmail(
                company.Email,
                string.IsNullOrEmpty(company.ContactName) ? company.Name : company.ContactName,
                company.Name,
                company.TaxNumber,
                s.EmployeeLimit,
                s.PeriodStart,
                s.PeriodEnd,
                s.AnnualAdhesionFee,
                s.PricePerEmployee,
                s.TotalAmount,
                s.Currency),
            cancellationToken);

        return UseCaseResult<CompanyDto>.Success(CompanyDto.From(company, s.EmployeeLimit));
    }

    public async Task<UseCaseResult<CompanyLogoFile>> GetLogoAsync(Guid id, CancellationToken cancellationToken)
    {
        var found = await GetAsync(id, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error!;
        }

        var logo = await companies.GetLogoAsync(id, cancellationToken);
        return logo is null
            ? CompanyErrors.LogoNotFound
            : UseCaseResult<CompanyLogoFile>.Success(new CompanyLogoFile(logo.ContentType, logo.Content));
    }

    /// <summary>Adesão da empresa (valores e cobranças), vista pelo administrador do tenant.</summary>
    public async Task<UseCaseResult<SubscriptionDto>> GetSubscriptionAsync(Guid id, CancellationToken cancellationToken)
    {
        var decision = access.CanInTenant(Permissions.CompaniesManage);
        if (!decision.Allowed)
        {
            return AccessControl.ToError(decision, context);
        }

        var company = await companies.GetAsync(id, cancellationToken);
        if (company is null || !access.CanAccessCompany(Permissions.CompaniesManage, company.TenantId, company.Id).Allowed)
        {
            return CompanyErrors.NotFound;
        }

        var subscription = await billing.GetActiveSubscriptionAsync(company.Id, cancellationToken);
        return subscription is null || subscription.TenantId != company.TenantId
            ? BillingErrors.SubscriptionNotFound
            : UseCaseResult<SubscriptionDto>.Success(SubscriptionDto.From(subscription, Today()));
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

        var limits = await EmployeeLimitsAsync([company.Id], cancellationToken);
        return UseCaseResult<CompanyDto>.Success(CompanyDto.From(company, limits.TryGetValue(company.Id, out var limit) ? limit : null));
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
        var limits = await EmployeeLimitsAsync([.. result.Items.Select(c => c.Id)], cancellationToken);
        return UseCaseResult<PagedResult<CompanyDto>>.Success(result.Map(c => CompanyDto.From(c, limits.TryGetValue(c.Id, out var limit) ? limit : null)));
    }

    /// <summary>Limite em vigor hoje (contratados + acréscimos válidos) de cada empresa com adesão activa.</summary>
    private async Task<Dictionary<Guid, int>> EmployeeLimitsAsync(IReadOnlyCollection<Guid> companyIds, CancellationToken cancellationToken)
    {
        var today = Today();
        var subscriptions = await billing.ListActiveSubscriptionsAsync(companyIds, cancellationToken);
        return subscriptions.ToDictionary(s => s.CompanyId, s => s.EffectiveEmployeeLimit(today));
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}
