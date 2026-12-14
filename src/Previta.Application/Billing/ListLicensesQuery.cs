using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Organization.Companies.Ports;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Security;
using Previta.Domain.Billing;
using Previta.Domain.Identity;

namespace Previta.Application.Billing;

public sealed record ListLicensesQuery(
    LicenseHolder Holder,
    Guid TargetId,
    int? Page,
    int? PageSize,
    string? Sort,
    string? Search,
    string? Status) : IQuery<PagedResult<LicenseDto>>
{
    internal LicenseTarget Target => Holder.ToDomain();
}

public static class LicenseSorting
{
    public const string SubmittedAt = "submittedAt";
    public const string Status = "status";
    public const string ValidFrom = "validFrom";
    public const string ValidUntil = "validUntil";
    public const string ProofName = "proofName";

    public static readonly SortOptions Options = new(
        new HashSet<string>(StringComparer.Ordinal) { SubmittedAt, Status, ValidFrom, ValidUntil, ProofName },
        $"-{SubmittedAt}");
}

internal sealed class ListLicensesQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<ListLicensesQuery>(access, Permissions.BillingManage);

internal sealed class ListLicensesQueryHandler(
    ITenantContext context,
    Ports.ILicenseRepository licenses,
    ICompanyRepository companies,
    ITenantRepository tenants)
    : IQueryHandler<ListLicensesQuery, PagedResult<LicenseDto>>
{
    public async Task<UseCaseResult<PagedResult<LicenseDto>>> HandleAsync(
        ListLicensesQuery request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var page = PageRequest.Create(request.Page, request.PageSize, request.Sort, request.Search, LicenseSorting.Options);
        if (page.IsFailure)
        {
            return page.Error;
        }

        var status = FilterParsing.ParseEnum<LicenseStatus>(request.Status, "status");
        if (status.IsFailure)
        {
            return status.Error;
        }

        if (context.TenantId is not { } tenantId || !await TargetExistsAsync(request.Target, request.TargetId, tenantId, cancellationToken))
        {
            return LicenseErrors.NotFound;
        }

        var records = await licenses.ListByTargetAsync(request.Target, request.TargetId, page.Value, status.Value, cancellationToken);
        return UseCaseResult<PagedResult<LicenseDto>>.Success(records.Map(LicenseDto.From));
    }

    private async Task<bool> TargetExistsAsync(LicenseTarget target, Guid targetId, Guid tenantId, CancellationToken ct) =>
        target switch
        {
            LicenseTarget.Organization => targetId == tenantId && await tenants.GetByIdAsync(targetId, ct) is not null,
            LicenseTarget.Company => await companies.GetAsync(targetId, ct) is { TenantId: var id } && id == tenantId,
            _ => false,
        };
}
