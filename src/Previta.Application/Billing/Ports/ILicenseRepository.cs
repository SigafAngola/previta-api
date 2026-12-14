using Previta.Application.Common;
using Previta.Domain.Billing;

namespace Previta.Application.Billing.Ports;

public interface ILicenseRepository
{
    Task<License?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<License>> ListByTargetAsync(LicenseTarget target, Guid targetId, CancellationToken cancellationToken);

    Task<PagedResult<License>> ListByTargetAsync(
        LicenseTarget target,
        Guid targetId,
        PageRequest page,
        LicenseStatus? status,
        CancellationToken cancellationToken);

    void Add(License license);
}
