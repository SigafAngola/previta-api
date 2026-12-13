using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Previta.Application.Common;
using Previta.Application.Platform.Billing;
using Previta.Domain.Platform.Billing;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>Tabelas do schema platform, sem RLS: o acesso é decidido nos casos de uso.</summary>
internal sealed class BillingRepository(PrevitaDbContext db) : IBillingRepository
{
    private static readonly Dictionary<string, Expression<Func<BillingPrice, object?>>> PriceSortFields = new(StringComparer.Ordinal)
    {
        [BillingPriceSorting.EffectiveFrom] = p => p.EffectiveFrom,
        [BillingPriceSorting.CreatedAt] = p => p.CreatedAt,
    };

    private static readonly Dictionary<string, Expression<Func<Subscription, object?>>> SubscriptionSortFields = new(StringComparer.Ordinal)
    {
        [SubscriptionSorting.PeriodEnd] = s => s.PeriodEnd,
        [SubscriptionSorting.PeriodStart] = s => s.PeriodStart,
        [SubscriptionSorting.CreatedAt] = s => s.CreatedAt,
    };

    public Task<BillingPrice?> GetCurrentPriceAsync(DateTimeOffset now, CancellationToken cancellationToken) =>
        db.BillingPrices
            .Where(p => p.EffectiveFrom <= now)
            .OrderByDescending(p => p.EffectiveFrom)
            .ThenByDescending(p => p.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<PagedResult<BillingPrice>> ListPricesAsync(PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(page);
        return db.BillingPrices.AsNoTracking().OrderBySpec(page.Sort, PriceSortFields, p => p.Id).ToPagedAsync(page, cancellationToken);
    }

    public void AddPrice(BillingPrice price) => db.BillingPrices.Add(price);

    public Task<Subscription?> GetActiveSubscriptionAsync(Guid companyId, CancellationToken cancellationToken) =>
        db.Subscriptions.FirstOrDefaultAsync(s => s.CompanyId == companyId && s.Status == SubscriptionStatus.Active, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, int>> GetEmployeeLimitsAsync(IReadOnlyCollection<Guid> companyIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(companyIds);
        if (companyIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var ids = companyIds.Distinct().ToList();
        return await db.Subscriptions.AsNoTracking()
            .Where(s => ids.Contains(s.CompanyId) && s.Status == SubscriptionStatus.Active)
            .ToDictionaryAsync(s => s.CompanyId, s => s.EmployeeLimit, cancellationToken);
    }

    public Task<PagedResult<Subscription>> ListSubscriptionsAsync(SubscriptionListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var subscriptions = db.Subscriptions.AsNoTracking();
        if (query.TenantId is { } tenantId)
        {
            subscriptions = subscriptions.Where(s => s.TenantId == tenantId);
        }

        if (query.CompanyId is { } companyId)
        {
            subscriptions = subscriptions.Where(s => s.CompanyId == companyId);
        }

        if (query.Status is { } status)
        {
            subscriptions = subscriptions.Where(s => s.Status == status);
        }

        if (query.HasOutstanding is { } outstanding)
        {
            subscriptions = outstanding
                ? subscriptions.Where(s => s.Charges.Any(c => c.Status == ChargeStatus.Unpaid))
                : subscriptions.Where(s => s.Charges.All(c => c.Status != ChargeStatus.Unpaid));
        }

        return subscriptions.OrderBySpec(query.Page.Sort, SubscriptionSortFields, s => s.Id).ToPagedAsync(query.Page, cancellationToken);
    }

    public void AddSubscription(Subscription subscription) => db.Subscriptions.Add(subscription);
}
