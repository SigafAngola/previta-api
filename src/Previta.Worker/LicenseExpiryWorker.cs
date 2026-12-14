using Microsoft.EntityFrameworkCore;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Security;
using Previta.Domain.Billing;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Tenants;
using Previta.Infrastructure.Persistence;

namespace Previta.Worker;

internal sealed partial class LicenseExpiryWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<LicenseExpiryWorker> logger) : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ExpireLicensesAsync(stoppingToken);

        using var timer = new PeriodicTimer(CheckInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await ExpireLicensesAsync(stoppingToken);
        }
    }

    private async Task ExpireLicensesAsync(CancellationToken cancellationToken)
    {
        var today = LicenseCalendar.Today(timeProvider.GetUtcNow());
        await using var rootScope = scopeFactory.CreateAsyncScope();
        var rootDb = rootScope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
        var tenantIds = await rootDb.Tenants.AsNoTracking().Select(tenant => tenant.Id).ToArrayAsync(cancellationToken);
        var expiredCount = 0;

        foreach (var tenantId in tenantIds)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<RequestContext>().Initialize(
                Guid.Empty,
                Guid.Empty,
                tenantId,
                null,
                new HashSet<string>(StringComparer.Ordinal),
                []);

            var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var active = await db.Licenses
                .Where(license => license.Status == LicenseStatus.Active)
                .ToListAsync(cancellationToken);
            var valid = active
                .Where(license => license.ValidFrom <= today && license.ValidUntil >= today)
                .ToArray();
            var expired = active.Where(license => license.ValidUntil < today).ToArray();
            var hasChanges = expired.Length > 0;

            foreach (var license in expired)
            {
                var expiration = license.Expire();
                if (expiration.IsFailure)
                {
                    throw new InvalidOperationException($"Não foi possível expirar a licença {license.Id}: {expiration.Error.Code}.");
                }

            }

            var tenant = await db.Tenants.FirstOrDefaultAsync(candidate => candidate.Id == tenantId, cancellationToken);
            if (tenant is not null && tenant.Status == TenantStatus.Active
                && !valid.Any(license => license.Target == LicenseTarget.Organization && license.TargetId == tenantId))
            {
                EnsureSuccess(tenant.Suspend(), tenantId);
                hasChanges = true;
                expiredCount++;
            }

            var companies = await db.Companies.ToListAsync(cancellationToken);
            foreach (var company in companies)
            {
                if (company.Status == CompanyStatus.Active
                    && !valid.Any(license => license.Target == LicenseTarget.Company && license.TargetId == company.Id))
                {
                    EnsureSuccess(company.Deactivate(), company.Id);
                    hasChanges = true;
                    expiredCount++;
                }
            }

            if (hasChanges && !await unitOfWork.TrySaveChangesAsync(cancellationToken))
            {
                throw new InvalidOperationException($"Não foi possível persistir a expiração de licenças do tenant {tenantId}.");
            }
        }

        if (expiredCount > 0)
        {
            LogExpired(logger, expiredCount);
        }
    }

    private static void EnsureSuccess(Previta.Domain.Common.Result result, Guid licenseId)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Não foi possível desactivar a entidade da licença {licenseId}: {result.Error.Code}.");
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Licenças expiradas e entidades desactivadas: {Count}")]
    private static partial void LogExpired(ILogger logger, int count);
}
