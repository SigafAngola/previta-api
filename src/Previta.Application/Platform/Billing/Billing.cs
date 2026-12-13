using FluentValidation;
using Previta.Application.Auditing;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Billing;

namespace Previta.Application.Platform.Billing;

/// <summary>Porta de persistência da tabela de preços e das subscrições (schema platform, sem RLS).</summary>
public interface IBillingRepository
{
    /// <summary>Versão em vigor: a mais recente com <c>EffectiveFrom</c> até <paramref name="now"/>.</summary>
    Task<BillingPrice?> GetCurrentPriceAsync(DateTimeOffset now, CancellationToken cancellationToken);

    Task<PagedResult<BillingPrice>> ListPricesAsync(PageRequest page, CancellationToken cancellationToken);

    void AddPrice(BillingPrice price);

    Task<Subscription?> GetActiveSubscriptionAsync(Guid companyId, CancellationToken cancellationToken);

    /// <summary>Adesões activas das empresas pedidas (as que não têm adesão ficam de fora), sem tracking.</summary>
    Task<IReadOnlyList<Subscription>> ListActiveSubscriptionsAsync(IReadOnlyCollection<Guid> companyIds, CancellationToken cancellationToken);

    Task<PagedResult<Subscription>> ListSubscriptionsAsync(SubscriptionListQuery query, CancellationToken cancellationToken);

    void AddSubscription(Subscription subscription);
}

public sealed record BillingPriceDto(Guid Id, decimal AnnualAdhesionFee, decimal PricePerEmployee, string Currency, DateTimeOffset EffectiveFrom, string Notes, DateTimeOffset CreatedAt)
{
    public static BillingPriceDto From(BillingPrice p)
    {
        ArgumentNullException.ThrowIfNull(p);
        return new(p.Id, p.AnnualAdhesionFee, p.PricePerEmployee, p.Currency, p.EffectiveFrom, p.Notes, p.CreatedAt);
    }
}

/// <summary>
/// Linha de cobrança. Nos acréscimos (<c>AdditionalEmployees</c>): <c>Period</c> (Annual, Monthly, Weekly),
/// <c>Periods</c> (meses ou semanas cobrados) e <c>ValidUntil</c> (último dia em que contam para o limite).
/// </summary>
public sealed record SubscriptionChargeDto(
    Guid Id,
    string Kind,
    int Quantity,
    decimal UnitPrice,
    decimal Amount,
    DateOnly IssuedOn,
    DateOnly? ValidUntil,
    string? Period,
    int? Periods,
    string Status);

public sealed record SubscriptionDto(
    Guid Id,
    Guid TenantId,
    Guid CompanyId,
    string Status,
    int EmployeeLimit,
    int BaseEmployeeLimit,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal AnnualAdhesionFee,
    decimal PricePerEmployee,
    string Currency,
    decimal TotalAmount,
    decimal OutstandingAmount,
    IReadOnlyList<SubscriptionChargeDto> Charges)
{
    /// <summary><c>EmployeeLimit</c> é o limite em vigor no dia <paramref name="today"/> (contratados + acréscimos válidos).</summary>
    public static SubscriptionDto From(Subscription s, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(s);
        return new(
            s.Id,
            s.TenantId,
            s.CompanyId,
            s.Status.ToString(),
            s.EffectiveEmployeeLimit(today),
            s.EmployeeLimit,
            s.PeriodStart,
            s.PeriodEnd,
            s.AnnualAdhesionFee,
            s.PricePerEmployee,
            s.Currency,
            s.TotalAmount,
            s.OutstandingAmount,
            [.. s.Charges
                .OrderBy(c => c.Kind)
                .ThenBy(c => c.IssuedOn)
                .ThenBy(c => c.Id)
                .Select(c => new SubscriptionChargeDto(c.Id, c.Kind.ToString(), c.Quantity, c.UnitPrice, c.Amount, c.IssuedOn, c.ValidUntil, c.Period?.ToString(), c.Periods, c.Status.ToString()))]);
    }
}

public static class BillingPriceSorting
{
    public const string EffectiveFrom = "effectiveFrom";
    public const string CreatedAt = "createdAt";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { EffectiveFrom, CreatedAt }, "-" + EffectiveFrom);
}

/// <summary>Filtros da listagem de adesões (equipa PREVITA).</summary>
public sealed record SubscriptionListQuery(PageRequest Page, Guid? TenantId, Guid? CompanyId, SubscriptionStatus? Status, bool? HasOutstanding);

public static class SubscriptionSorting
{
    public const string PeriodEnd = "periodEnd";
    public const string PeriodStart = "periodStart";
    public const string CreatedAt = "createdAt";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { PeriodEnd, PeriodStart, CreatedAt }, "-" + CreatedAt);
}

/// <summary>
/// Acrescentar colaboradores a uma empresa: <c>Period</c> = Annual (no pacote anual, até ao fim do período),
/// Monthly ou Weekly; <c>Periods</c> = número de meses ou semanas (ignorado no anual, por omissão 1).
/// </summary>
public sealed record AddEmployeesCommand(int? Quantity, string? Period, int? Periods, string? Reason);

public sealed class AddEmployeesValidator : AbstractValidator<AddEmployeesCommand>
{
    public AddEmployeesValidator()
    {
        RuleFor(c => c.Quantity).NotNull().InclusiveBetween(1, Subscription.MaxEmployeeLimit);
        RuleFor(c => c.Period).NotEmpty()
            .Must(p => Enum.TryParse<ExtensionPeriod>(p, ignoreCase: true, out var v) && Enum.IsDefined(v))
            .WithMessage("Período inválido. Valores permitidos: Annual, Monthly, Weekly.");
        RuleFor(c => c.Periods).InclusiveBetween(1, Subscription.MaxWeeks);
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(500);
    }
}

/// <summary>Valor anual por colaborador negociado para uma empresa (o valor não é igual para todas as empresas).</summary>
public sealed record SetCompanyPriceCommand(decimal? PricePerEmployee, string? Reason);

public sealed class SetCompanyPriceValidator : AbstractValidator<SetCompanyPriceCommand>
{
    public SetCompanyPriceValidator()
    {
        RuleFor(c => c.PricePerEmployee).NotNull().GreaterThanOrEqualTo(0).LessThanOrEqualTo(BillingPrice.MaxAmount).PrecisionScale(15, 2, true);
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(500);
    }
}

/// <summary>Nova versão da tabela de preços. Sem <c>EffectiveFrom</c>, entra em vigor imediatamente.</summary>
public sealed record SetBillingPriceCommand(decimal? AnnualAdhesionFee, decimal? PricePerEmployee, DateTimeOffset? EffectiveFrom, string? Notes);

public sealed class SetBillingPriceValidator : AbstractValidator<SetBillingPriceCommand>
{
    public SetBillingPriceValidator()
    {
        RuleFor(c => c.AnnualAdhesionFee).NotNull().GreaterThan(0).LessThanOrEqualTo(BillingPrice.MaxAmount).PrecisionScale(15, 2, true);
        RuleFor(c => c.PricePerEmployee).NotNull().GreaterThanOrEqualTo(0).LessThanOrEqualTo(BillingPrice.MaxAmount).PrecisionScale(15, 2, true);
        RuleFor(c => c.Notes).MaximumLength(BillingPrice.NotesMaxLength);
    }
}

public sealed class BillingHandlers(
    IValidator<SetBillingPriceCommand> validator,
    IValidator<AddEmployeesCommand> addEmployeesValidator,
    IValidator<SetCompanyPriceCommand> companyPriceValidator,
    ITenantContext context,
    AccessControl access,
    IBillingRepository billing,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock)
{
    public async Task<UseCaseResult<BillingPriceDto>> SetPriceAsync(SetBillingPriceCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var decision = access.CanOnPlatform(Permissions.PlatformBillingManage);
        if (!decision.Allowed)
        {
            await audit.WriteAsync(new AuditEntry("platform.billing_price_set", AuditOutcomes.Denied, ActorUserId: context.UserId, Reason: decision.Reason), cancellationToken);
            return AccessControl.ToError(decision, context);
        }

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<BillingPriceDto>.Invalid(validation.ToError());
        }

        var now = clock.GetUtcNow();
        var created = BillingPrice.Create(Guid.CreateVersion7(), command.AnnualAdhesionFee!.Value, command.PricePerEmployee!.Value, command.EffectiveFrom ?? now, command.Notes);
        if (created.IsFailure)
        {
            return created.Error;
        }

        billing.AddPrice(created.Value);
        _ = await unitOfWork.TrySaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            new AuditEntry("platform.billing_price_set", AuditOutcomes.Success, ActorUserId: context.UserId, ResourceType: "billing_price", ResourceId: created.Value.Id),
            cancellationToken);
        return UseCaseResult<BillingPriceDto>.Success(BillingPriceDto.From(created.Value));
    }

    public async Task<UseCaseResult<BillingPriceDto>> GetCurrentPriceAsync(CancellationToken cancellationToken)
    {
        var decision = access.CanOnPlatform(Permissions.PlatformBillingManage);
        if (!decision.Allowed)
        {
            return AccessControl.ToError(decision, context);
        }

        var price = await billing.GetCurrentPriceAsync(clock.GetUtcNow(), cancellationToken);
        return price is null ? BillingErrors.PricingNotConfigured : UseCaseResult<BillingPriceDto>.Success(BillingPriceDto.From(price));
    }

    public async Task<UseCaseResult<PagedResult<BillingPriceDto>>> ListPricesAsync(int? page, int? pageSize, string? sort, CancellationToken cancellationToken)
    {
        var decision = access.CanOnPlatform(Permissions.PlatformBillingManage);
        if (!decision.Allowed)
        {
            return AccessControl.ToError(decision, context);
        }

        var request = PageRequest.Create(page, pageSize, sort, null, BillingPriceSorting.Options);
        if (request.IsFailure)
        {
            return request.Error;
        }

        var result = await billing.ListPricesAsync(request.Value, cancellationToken);
        return UseCaseResult<PagedResult<BillingPriceDto>>.Success(result.Map(BillingPriceDto.From));
    }

    public async Task<UseCaseResult<SubscriptionDto>> GetSubscriptionAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var decision = access.CanOnPlatform(Permissions.PlatformBillingManage);
        if (!decision.Allowed)
        {
            return AccessControl.ToError(decision, context);
        }

        var subscription = await billing.GetActiveSubscriptionAsync(companyId, cancellationToken);
        return subscription is null ? BillingErrors.SubscriptionNotFound : UseCaseResult<SubscriptionDto>.Success(SubscriptionDto.From(subscription, Today()));
    }

    public async Task<UseCaseResult<PagedResult<SubscriptionDto>>> ListSubscriptionsAsync(
        int? page, int? pageSize, string? sort, Guid? tenantId, Guid? companyId, string? status, bool? hasOutstanding, CancellationToken cancellationToken)
    {
        var decision = access.CanOnPlatform(Permissions.PlatformBillingManage);
        if (!decision.Allowed)
        {
            return AccessControl.ToError(decision, context);
        }

        var request = PageRequest.Create(page, pageSize, sort, null, SubscriptionSorting.Options);
        if (request.IsFailure)
        {
            return request.Error;
        }

        var parsedStatus = FilterParsing.ParseEnum<SubscriptionStatus>(status, "status");
        if (parsedStatus.IsFailure)
        {
            return parsedStatus.Error;
        }

        var result = await billing.ListSubscriptionsAsync(new SubscriptionListQuery(request.Value, tenantId, companyId, parsedStatus.Value, hasOutstanding), cancellationToken);
        var today = Today();
        return UseCaseResult<PagedResult<SubscriptionDto>>.Success(result.Map(s => SubscriptionDto.From(s, today)));
    }

    /// <summary>
    /// Só a equipa PREVITA acrescenta colaboradores a uma empresa: no pacote anual, por meses ou por semanas, cobrando
    /// esse tempo. Fica auditado com o motivo.
    /// </summary>
    public async Task<UseCaseResult<SubscriptionDto>> AddEmployeesAsync(Guid companyId, AddEmployeesCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var decision = access.CanOnPlatform(Permissions.PlatformBillingManage);
        if (!decision.Allowed)
        {
            await audit.WriteAsync(new AuditEntry("platform.employees_add", AuditOutcomes.Denied, context.TenantId, context.UserId, "company", companyId, decision.Reason), cancellationToken);
            return AccessControl.ToError(decision, context);
        }

        var validation = await addEmployeesValidator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<SubscriptionDto>.Invalid(validation.ToError());
        }

        var subscription = await billing.GetActiveSubscriptionAsync(companyId, cancellationToken);
        if (subscription is null)
        {
            return BillingErrors.SubscriptionNotFound;
        }

        var period = Enum.Parse<ExtensionPeriod>(command.Period!, ignoreCase: true);
        var today = Today();
        var added = subscription.AddEmployees(command.Quantity!.Value, period, command.Periods ?? 1, today);
        if (added.IsFailure)
        {
            return added.Error;
        }

        _ = await unitOfWork.TrySaveChangesAsync(cancellationToken);
        var charge = added.Value;
        await audit.WriteAsync(
            new AuditEntry(
                "platform.employees_add",
                AuditOutcomes.Success,
                subscription.TenantId,
                context.UserId,
                "company",
                companyId,
                $"+{charge.Quantity} {period} x{charge.Periods} até {charge.ValidUntil:yyyy-MM-dd}: {command.Reason!.Trim()}"),
            cancellationToken);
        return UseCaseResult<SubscriptionDto>.Success(SubscriptionDto.From(subscription, today));
    }

    /// <summary>Define o valor por colaborador negociado com a empresa. Auditado com o valor anterior e o motivo.</summary>
    public async Task<UseCaseResult<SubscriptionDto>> SetCompanyPriceAsync(Guid companyId, SetCompanyPriceCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var decision = access.CanOnPlatform(Permissions.PlatformBillingManage);
        if (!decision.Allowed)
        {
            await audit.WriteAsync(new AuditEntry("platform.company_price_set", AuditOutcomes.Denied, context.TenantId, context.UserId, "company", companyId, decision.Reason), cancellationToken);
            return AccessControl.ToError(decision, context);
        }

        var validation = await companyPriceValidator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return UseCaseResult<SubscriptionDto>.Invalid(validation.ToError());
        }

        var subscription = await billing.GetActiveSubscriptionAsync(companyId, cancellationToken);
        if (subscription is null)
        {
            return BillingErrors.SubscriptionNotFound;
        }

        var previous = subscription.PricePerEmployee;
        var set = subscription.SetPricePerEmployee(command.PricePerEmployee!.Value);
        if (set.IsFailure)
        {
            return set.Error;
        }

        _ = await unitOfWork.TrySaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            new AuditEntry(
                "platform.company_price_set",
                AuditOutcomes.Success,
                subscription.TenantId,
                context.UserId,
                "company",
                companyId,
                string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{previous}->{subscription.PricePerEmployee}: {command.Reason!.Trim()}")),
            cancellationToken);
        return UseCaseResult<SubscriptionDto>.Success(SubscriptionDto.From(subscription, Today()));
    }

    private DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}
