using Previta.Application.Abstractions.Messaging;
using Previta.Application.Billing.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Billing;
using Previta.Domain.Identity;

namespace Previta.Application.Billing;

public sealed record GetLicenseQuery(Guid LicenseId, LicenseHolder Holder, Guid TargetId) : IQuery<LicenseDto>
{
    internal LicenseTarget Target => Holder.ToDomain();
}

internal sealed class GetLicenseQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetLicenseQuery>(access, Permissions.BillingManage);

internal sealed class GetLicenseQueryHandler(
    ITenantContext context,
    ILicenseRepository licenses) : IQueryHandler<GetLicenseQuery, LicenseDto>
{
    public async Task<UseCaseResult<LicenseDto>> HandleAsync(GetLicenseQuery request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var license = await licenses.GetByIdAsync(request.LicenseId, cancellationToken);
        if (license is null || license.Target != request.Target || license.TargetId != request.TargetId
            || license.TenantId != context.TenantId)
        {
            return LicenseErrors.NotFound;
        }

        return UseCaseResult<LicenseDto>.Success(LicenseDto.From(license));
    }
}

public sealed record GetLicenseProofQuery(Guid LicenseId, LicenseHolder Holder, Guid TargetId) : IQuery<LicenseProofDownload>
{
    internal LicenseTarget Target => Holder.ToDomain();
}

public sealed record LicenseProofDownload(Stream Contents, string FileName, string ContentType);

internal sealed class GetLicenseProofQueryAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<GetLicenseProofQuery>(access, Permissions.BillingManage);

internal sealed class GetLicenseProofQueryHandler(
    ITenantContext context,
    ILicenseRepository licenses,
    IPaymentProofStore proofs) : IQueryHandler<GetLicenseProofQuery, LicenseProofDownload>
{
    public async Task<UseCaseResult<LicenseProofDownload>> HandleAsync(
        GetLicenseProofQuery request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var license = await licenses.GetByIdAsync(request.LicenseId, cancellationToken);
        if (license is null || license.Target != request.Target || license.TargetId != request.TargetId
            || license.TenantId != context.TenantId)
        {
            return LicenseErrors.NotFound;
        }

        if (!license.HasProof)
        {
            return LicenseErrors.ProofUnavailable;
        }

        var stream = await proofs.OpenReadAsync(license.Id, cancellationToken);
        return UseCaseResult<LicenseProofDownload>.Success(
            new LicenseProofDownload(stream, license.ProofName, license.ContentType));
    }
}
