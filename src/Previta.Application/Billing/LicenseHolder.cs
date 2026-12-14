using Previta.Domain.Billing;

namespace Previta.Application.Billing;

/// <summary>Titular de uma licença, como a API o conhece (o domínio fica atrás dos casos de uso).</summary>
public enum LicenseHolder
{
    Organization,
    Company,
}

internal static class LicenseHolderMapping
{
    public static LicenseTarget ToDomain(this LicenseHolder holder) => holder switch
    {
        LicenseHolder.Organization => LicenseTarget.Organization,
        LicenseHolder.Company => LicenseTarget.Company,
        _ => throw new ArgumentOutOfRangeException(nameof(holder), holder, null),
    };
}
