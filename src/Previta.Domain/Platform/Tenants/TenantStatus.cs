namespace Previta.Domain.Platform.Tenants;

/// <summary>
/// Estado operacional do tenant. A licença e o comprovativo são controlados no contexto Billing.
/// </summary>
public enum TenantStatus
{
    Active,
    Suspended,
}
