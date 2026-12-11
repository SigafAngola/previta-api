namespace Previta.Domain.Platform.Tenants;

/// <summary>
/// Estado operacional do tenant. Os estados da subscrição (Activa, Pendente de pagamento, Suspensa...)
/// pertencem ao agregado Subscription (ADR-017) e não são duplicados aqui.
/// </summary>
public enum TenantStatus
{
    Active,
    Suspended,
}
