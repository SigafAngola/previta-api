using Previta.Application.Common;
using Previta.Domain.Platform.Billing;

namespace Previta.Application.Platform.Billing.Ports;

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
