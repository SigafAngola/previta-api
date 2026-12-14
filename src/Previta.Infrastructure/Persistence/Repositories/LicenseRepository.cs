using Microsoft.EntityFrameworkCore;
using Previta.Application.Billing;
using Previta.Application.Billing.Ports;
using Previta.Application.Common;
using Previta.Domain.Billing;

namespace Previta.Infrastructure.Persistence.Repositories;

internal sealed class LicenseRepository(PrevitaDbContext db) : ILicenseRepository
{
    public Task<License?> GetByIdAsync(Guid id, CancellationToken cancellationToken) =>
        db.Licenses.FirstOrDefaultAsync(license => license.Id == id, cancellationToken);

    public async Task<IReadOnlyList<License>> ListByTargetAsync(
        LicenseTarget target,
        Guid targetId,
        CancellationToken cancellationToken) =>
        await db.Licenses
            .Where(license => license.Target == target && license.TargetId == targetId)
            .OrderByDescending(license => license.SubmittedAt)
            .ToListAsync(cancellationToken);

    public async Task<PagedResult<License>> ListByTargetAsync(
        LicenseTarget target,
        Guid targetId,
        PageRequest page,
        LicenseStatus? status,
        CancellationToken cancellationToken)
    {
        var query = db.Licenses
            .Where(license => license.Target == target && license.TargetId == targetId);

        if (status is { } licenseStatus)
        {
            query = query.Where(license => license.Status == licenseStatus);
        }

        if (page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            query = query.Where(license =>
                EF.Functions.ILike(license.ProofName, pattern)
                || (license.RejectionReason != null && EF.Functions.ILike(license.RejectionReason, pattern)));
        }

        var fields = new Dictionary<string, System.Linq.Expressions.Expression<Func<License, object?>>>(StringComparer.Ordinal)
        {
            [LicenseSorting.SubmittedAt] = license => license.SubmittedAt,
            [LicenseSorting.Status] = license => license.Status,
            [LicenseSorting.ValidFrom] = license => license.ValidFrom,
            [LicenseSorting.ValidUntil] = license => license.ValidUntil,
            [LicenseSorting.ProofName] = license => license.ProofName,
        };
        var ordered = query.OrderBySpec(page.Sort, fields, license => license.Id);
        return await ordered.ToPagedAsync(page, cancellationToken);
    }

    public void Add(License license) => db.Licenses.Add(license);
}
