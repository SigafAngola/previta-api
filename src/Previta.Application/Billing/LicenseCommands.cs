using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Billing.Ports;
using Previta.Application.Common;
using Previta.Application.Identity;
using Previta.Application.Organization.Companies;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Security;
using Previta.Domain.Billing;
using Previta.Domain.Common;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Billing;

public sealed record SubmitLicenseProofCommand(
    LicenseHolder Holder,
    Guid TargetId,
    string? ProofName,
    string? ContentType,
    byte[]? Contents) : ICommand<LicenseDto>, IAuditedRequest
{
    internal LicenseTarget Target => Holder.ToDomain();

    public const string AuditAction = "billing.license_proof_submit";

    string IAuditedRequest.AuditAction => AuditAction;
}

public sealed record ApproveLicenseCommand(
    Guid LicenseId,
    LicenseHolder Holder,
    Guid TargetId,
    DateOnly ValidFrom,
    DateOnly ValidUntil,
    long? ExpectedVersion) : ICommand<LicenseDto>, IAuditedRequest
{
    internal LicenseTarget Target => Holder.ToDomain();

    public const string AuditAction = "billing.license_approve";

    string IAuditedRequest.AuditAction => AuditAction;
}

public sealed record ActivateLicenseWithoutProofCommand(
    Guid CompanyId,
    DateOnly ValidFrom,
    DateOnly ValidUntil,
    string? Reason) : ICommand<LicenseDto>, IAuditedRequest
{
    public const string AuditAction = "billing.license_activate_without_proof";

    string IAuditedRequest.AuditAction => AuditAction;
}

public sealed record ActivateAllCompanyLicensesWithoutProofCommand(
    DateOnly ValidFrom,
    DateOnly ValidUntil,
    string? Reason) : ICommand<BulkCompanyLicenseActivationResult>, IAuditedRequest
{
    public const string AuditAction = "billing.license_activate_without_proof";

    string IAuditedRequest.AuditAction => AuditAction;
}

public sealed record BulkCompanyLicenseActivationResult(
    int ActivatedCount,
    int AlreadyLicensedCount,
    IReadOnlyList<Guid> ActivatedCompanyIds);

public sealed record RejectLicenseCommand(
    Guid LicenseId,
    LicenseHolder Holder,
    Guid TargetId,
    string? Reason,
    long? ExpectedVersion) : ICommand<LicenseDto>, IAuditedRequest
{
    internal LicenseTarget Target => Holder.ToDomain();

    public const string AuditAction = "billing.license_reject";

    string IAuditedRequest.AuditAction => AuditAction;
}

internal sealed class SubmitLicenseProofCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<SubmitLicenseProofCommand>(access, Permissions.BillingManage);

internal sealed class ApproveLicenseCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ApproveLicenseCommand>(access, Permissions.BillingManage);

internal sealed class ActivateLicenseWithoutProofCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ActivateLicenseWithoutProofCommand>(access, Permissions.BillingManage);

internal sealed class ActivateAllCompanyLicensesWithoutProofCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ActivateAllCompanyLicensesWithoutProofCommand>(access, Permissions.BillingManage);

internal sealed class RejectLicenseCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<RejectLicenseCommand>(access, Permissions.BillingManage);

internal sealed class SubmitLicenseProofCommandHandler(
    ITenantContext context,
    ILicenseRepository licenses,
    ICompanyRepository companies,
    ITenantRepository tenants,
    IPaymentProofStore proofs,
    IUnitOfWork unitOfWork,
    IAuditWriter audit,
    TimeProvider timeProvider) : ICommandHandler<SubmitLicenseProofCommand, LicenseDto>
{
    public async Task<UseCaseResult<LicenseDto>> HandleAsync(SubmitLicenseProofCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (context.TenantId is not { } tenantId
            || !await TargetExistsAsync(request.Target, request.TargetId, tenantId, cancellationToken))
        {
            return LicenseErrors.NotFound;
        }

        var existing = await licenses.ListByTargetAsync(request.Target, request.TargetId, cancellationToken);
        if (existing.Any(license => license.Status == LicenseStatus.Pending))
        {
            return LicenseErrors.PendingExists;
        }

        var contents = request.Contents ?? [];
        var licenseId = Guid.CreateVersion7();
        var submitted = License.Submit(
            licenseId,
            tenantId,
            request.TargetId,
            request.Target,
            request.ProofName,
            request.ContentType,
            contents.LongLength,
            timeProvider.GetUtcNow());
        if (submitted.IsFailure)
        {
            return submitted.Error;
        }

        var persisted = false;
        try
        {
            await proofs.StoreAsync(licenseId, contents, cancellationToken);
            licenses.Add(submitted.Value);
            if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
            {
                return ConcurrencyErrors.Conflict;
            }

            persisted = true;
            await audit.WriteAsync(
                new AuditEntry(SubmitLicenseProofCommand.AuditAction, AuditOutcomes.Success, tenantId, context.UserId, "license", licenseId),
                cancellationToken);
            return UseCaseResult<LicenseDto>.Success(LicenseDto.From(submitted.Value));
        }
        finally
        {
            if (!persisted)
            {
                await proofs.DeleteAsync(licenseId, CancellationToken.None);
            }
        }
    }

    private async Task<bool> TargetExistsAsync(LicenseTarget target, Guid targetId, Guid tenantId, CancellationToken ct) =>
        target switch
        {
            LicenseTarget.Organization => targetId == tenantId && await tenants.GetByIdAsync(targetId, ct) is not null,
            LicenseTarget.Company => await companies.GetAsync(targetId, ct) is { TenantId: var id } && id == tenantId,
            _ => false,
        };
}

internal sealed class ApproveLicenseCommandHandler(
    ITenantContext context,
    ILicenseRepository licenses,
    ICompanyRepository companies,
    ITenantRepository tenants,
    IUnitOfWork unitOfWork,
    IAuditWriter audit,
    CompanyWelcome welcome,
    TimeProvider timeProvider) : ICommandHandler<ApproveLicenseCommand, LicenseDto>
{
    public async Task<UseCaseResult<LicenseDto>> HandleAsync(ApproveLicenseCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var license = await licenses.GetByIdAsync(request.LicenseId, cancellationToken);
        if (license is null || license.Target != request.Target || license.TargetId != request.TargetId)
        {
            return LicenseErrors.NotFound;
        }

        if (!ConcurrencyErrors.Matches(request.ExpectedVersion, license.Version))
        {
            return ConcurrencyErrors.VersionMismatch;
        }

        var now = timeProvider.GetUtcNow();
        var today = LicenseCalendar.Today(now);
        if (request.ValidFrom > today || request.ValidUntil < today)
        {
            return LicenseErrors.InvalidPeriod;
        }

        var approved = license.Approve(request.ValidFrom, request.ValidUntil, context.UserId ?? Guid.Empty, now);
        if (approved.IsFailure)
        {
            return approved.Error;
        }

        var targetResult = await ActivateTargetAsync(request.Target, request.TargetId, cancellationToken);
        if (targetResult.IsFailure)
        {
            return targetResult.Error;
        }

        var history = await licenses.ListByTargetAsync(request.Target, request.TargetId, cancellationToken);
        var firstActivation = request.Target == LicenseTarget.Company && CompanyWelcome.IsFirstActivation(history, license.Id);
        foreach (var previous in history.Where(candidate => candidate.Id != license.Id))
        {
            previous.Supersede();
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(
            new AuditEntry(ApproveLicenseCommand.AuditAction, AuditOutcomes.Success, context.TenantId, context.UserId, "license", license.Id),
            cancellationToken);
        if (firstActivation && await companies.GetAsync(request.TargetId, cancellationToken) is { } company)
        {
            await welcome.SendAsync(company, license, cancellationToken);
        }

        return UseCaseResult<LicenseDto>.Success(LicenseDto.From(license));
    }

    private async Task<Result> ActivateTargetAsync(LicenseTarget target, Guid targetId, CancellationToken ct)
    {
        if (target == LicenseTarget.Organization)
        {
            if (context.TenantId != targetId)
            {
                return Result.Failure(LicenseErrors.NotFound);
            }

            var tenant = await tenants.GetByIdAsync(targetId, ct);
            if (tenant is null)
            {
                return Result.Failure(LicenseErrors.NotFound);
            }

            return tenant.Status == TenantStatus.Suspended ? tenant.Reactivate() : Result.Success();
        }

        var company = await companies.GetAsync(targetId, ct);
        if (company is null || company.TenantId != context.TenantId)
        {
            return Result.Failure(LicenseErrors.NotFound);
        }

        return company.Status == CompanyStatus.Inactive ? company.Activate() : Result.Success();
    }

}

internal sealed class ActivateLicenseWithoutProofCommandHandler(
    ITenantContext context,
    ILicenseRepository licenses,
    ICompanyRepository companies,
    IUnitOfWork unitOfWork,
    IAuditWriter audit,
    CompanyWelcome welcome,
    TimeProvider timeProvider) : ICommandHandler<ActivateLicenseWithoutProofCommand, LicenseDto>
{
    public async Task<UseCaseResult<LicenseDto>> HandleAsync(
        ActivateLicenseWithoutProofCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (context.TenantId is not { } tenantId || request.CompanyId == Guid.Empty)
        {
            return LicenseErrors.NotFound;
        }

        var company = await companies.GetAsync(request.CompanyId, cancellationToken);
        if (company is null || company.TenantId != tenantId)
        {
            return LicenseErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var today = LicenseCalendar.Today(now);
        if (request.ValidFrom > today || request.ValidUntil < today)
        {
            return LicenseErrors.InvalidPeriod;
        }

        var history = await licenses.ListByTargetAsync(LicenseTarget.Company, company.Id, cancellationToken);
        if (history.Any(license => license.Status == LicenseStatus.Pending))
        {
            return LicenseErrors.PendingExists;
        }

        if (history.Any(license => license.Status == LicenseStatus.Active
            && license.ValidFrom <= today && license.ValidUntil >= today))
        {
            return LicenseErrors.ActiveExists;
        }

        var created = License.ActivateWithoutProof(
            Guid.CreateVersion7(),
            tenantId,
            company.Id,
            LicenseTarget.Company,
            request.ValidFrom,
            request.ValidUntil,
            request.Reason,
            context.UserId ?? Guid.Empty,
            now);
        if (created.IsFailure)
        {
            return created.Error;
        }

        if (company.Status == CompanyStatus.Inactive)
        {
            var activated = company.Activate();
            if (activated.IsFailure)
            {
                return activated.Error;
            }
        }

        foreach (var previous in history)
        {
            previous.Supersede();
        }

        licenses.Add(created.Value);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(
            new AuditEntry(
                ActivateLicenseWithoutProofCommand.AuditAction,
                AuditOutcomes.Success,
                tenantId,
                context.UserId,
                "license",
                created.Value.Id,
                request.Reason?.Trim()),
            cancellationToken);
        if (CompanyWelcome.IsFirstActivation(history, created.Value.Id))
        {
            await welcome.SendAsync(company, created.Value, cancellationToken);
        }

        return UseCaseResult<LicenseDto>.Success(LicenseDto.From(created.Value));
    }
}

internal sealed class ActivateAllCompanyLicensesWithoutProofCommandHandler(
    ITenantContext context,
    ILicenseRepository licenses,
    ICompanyRepository companies,
    IUnitOfWork unitOfWork,
    IAuditWriter audit,
    CompanyWelcome welcome,
    TimeProvider timeProvider) : ICommandHandler<ActivateAllCompanyLicensesWithoutProofCommand, BulkCompanyLicenseActivationResult>
{
    private const int PageSize = 100;

    public async Task<UseCaseResult<BulkCompanyLicenseActivationResult>> HandleAsync(
        ActivateAllCompanyLicensesWithoutProofCommand request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        var now = timeProvider.GetUtcNow();
        var today = LicenseCalendar.Today(now);
        if (request.ValidFrom > today || request.ValidUntil < today)
        {
            return LicenseErrors.InvalidPeriod;
        }

        var reason = request.Reason?.Trim();
        if (reason is not { Length: >= 10 and <= License.ProofExceptionReasonMaxLength })
        {
            return LicenseErrors.InvalidProofException;
        }

        var companiesInTenant = await GetAllCompaniesAsync(cancellationToken);
        var histories = new Dictionary<Guid, IReadOnlyList<License>>();
        foreach (var company in companiesInTenant)
        {
            var history = await licenses.ListByTargetAsync(LicenseTarget.Company, company.Id, cancellationToken);
            if (history.Any(license => license.Status == LicenseStatus.Pending))
            {
                return LicenseErrors.PendingExists;
            }

            histories.Add(company.Id, history);
        }

        var activatedCompanyIds = new List<Guid>();
        var createdLicenses = new List<License>();
        var welcomes = new List<(Company Company, License License)>();
        var alreadyLicensedCount = 0;
        foreach (var company in companiesInTenant)
        {
            var history = histories[company.Id];
            if (history.Any(license => license.Status == LicenseStatus.Active
                && license.ValidFrom <= today && license.ValidUntil >= today))
            {
                alreadyLicensedCount++;
                continue;
            }

            var activated = License.ActivateWithoutProof(
                Guid.CreateVersion7(),
                tenantId,
                company.Id,
                LicenseTarget.Company,
                request.ValidFrom,
                request.ValidUntil,
                reason,
                context.UserId ?? Guid.Empty,
                now);
            if (activated.IsFailure)
            {
                return activated.Error;
            }

            var trackedCompany = await companies.GetAsync(company.Id, cancellationToken);
            if (trackedCompany is null || trackedCompany.TenantId != tenantId)
            {
                return LicenseErrors.NotFound;
            }

            if (trackedCompany.Status == CompanyStatus.Inactive)
            {
                var companyActivation = trackedCompany.Activate();
                if (companyActivation.IsFailure)
                {
                    return companyActivation.Error;
                }
            }

            foreach (var previous in history)
            {
                previous.Supersede();
            }

            licenses.Add(activated.Value);
            createdLicenses.Add(activated.Value);
            activatedCompanyIds.Add(company.Id);
            if (CompanyWelcome.IsFirstActivation(history, activated.Value.Id))
            {
                welcomes.Add((trackedCompany, activated.Value));
            }
        }

        if (createdLicenses.Count == 0)
        {
            return UseCaseResult<BulkCompanyLicenseActivationResult>.Success(
                new BulkCompanyLicenseActivationResult(0, alreadyLicensedCount, []));
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        foreach (var license in createdLicenses)
        {
            await audit.WriteAsync(
                new AuditEntry(
                    ActivateAllCompanyLicensesWithoutProofCommand.AuditAction,
                    AuditOutcomes.Success,
                    tenantId,
                    context.UserId,
                    "license",
                    license.Id,
                    reason),
                cancellationToken);
        }

        foreach (var (company, license) in welcomes)
        {
            await welcome.SendAsync(company, license, cancellationToken);
        }

        return UseCaseResult<BulkCompanyLicenseActivationResult>.Success(
            new BulkCompanyLicenseActivationResult(createdLicenses.Count, alreadyLicensedCount, activatedCompanyIds));
    }

    private async Task<IReadOnlyList<Company>> GetAllCompaniesAsync(CancellationToken cancellationToken)
    {
        var result = new List<Company>();
        var pageNumber = 1;
        while (true)
        {
            var page = PageRequest.Create(
                pageNumber,
                PageSize,
                CompanySorting.Name,
                null,
                CompanySorting.Options);
            if (page.IsFailure)
            {
                throw new InvalidOperationException("The fixed company-list page parameters are invalid.");
            }

            var current = await companies.ListAsync(
                new CompanyListQuery(page.Value, null),
                context.CompanyScope,
                cancellationToken);
            result.AddRange(current.Items);
            if (!current.HasNextPage)
            {
                return result;
            }

            pageNumber++;
        }
    }
}

internal sealed class RejectLicenseCommandHandler(
    ITenantContext context,
    ILicenseRepository licenses,
    IUnitOfWork unitOfWork,
    IAuditWriter audit,
    TimeProvider timeProvider) : ICommandHandler<RejectLicenseCommand, LicenseDto>
{
    public async Task<UseCaseResult<LicenseDto>> HandleAsync(RejectLicenseCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var license = await licenses.GetByIdAsync(request.LicenseId, cancellationToken);
        if (license is null || license.Target != request.Target || license.TargetId != request.TargetId)
        {
            return LicenseErrors.NotFound;
        }

        if (!ConcurrencyErrors.Matches(request.ExpectedVersion, license.Version))
        {
            return ConcurrencyErrors.VersionMismatch;
        }

        var rejected = license.Reject(request.Reason, context.UserId ?? Guid.Empty, timeProvider.GetUtcNow());
        if (rejected.IsFailure)
        {
            return rejected.Error;
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ConcurrencyErrors.Conflict;
        }

        await audit.WriteAsync(
            new AuditEntry(RejectLicenseCommand.AuditAction, AuditOutcomes.Success, context.TenantId, context.UserId, "license", license.Id),
            cancellationToken);
        return UseCaseResult<LicenseDto>.Success(LicenseDto.From(license));
    }
}
