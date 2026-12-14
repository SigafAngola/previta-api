using Previta.Application.Platform.Billing;
using Previta.Application.Platform.Billing.Ports;

namespace Previta.Application.Organization.Companies;

/// <summary>Limite de colaboradores em vigor hoje (contratados + acréscimos válidos) de cada empresa com adesão activa.</summary>
internal sealed class CompanyEmployeeLimits(IBillingRepository billing, TimeProvider clock)
{
    public DateOnly Today() => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

    public async Task<IReadOnlyDictionary<Guid, int>> ForAsync(IReadOnlyCollection<Guid> companyIds, CancellationToken cancellationToken)
    {
        if (companyIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        var today = Today();
        var subscriptions = await billing.ListActiveSubscriptionsAsync(companyIds, cancellationToken);
        return subscriptions.ToDictionary(s => s.CompanyId, s => s.EffectiveEmployeeLimit(today));
    }

    public async Task<int?> ForAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var limits = await ForAsync([companyId], cancellationToken);
        return limits.TryGetValue(companyId, out var limit) ? limit : null;
    }
}
