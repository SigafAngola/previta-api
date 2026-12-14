using Previta.Domain.Billing;

namespace Previta.Application.Billing;

public sealed record LicenseDto(
    Guid Id,
    Guid TargetId,
    string Target,
    string Status,
    string ProofName,
    string ContentType,
    long ProofLength,
    bool HasProof,
    string? ProofExceptionReason,
    DateTimeOffset SubmittedAt,
    DateOnly? ValidFrom,
    DateOnly? ValidUntil,
    Guid? ReviewedBy,
    DateTimeOffset? ReviewedAt,
    string? RejectionReason,
    long Version)
{
    public static LicenseDto From(License license)
    {
        ArgumentNullException.ThrowIfNull(license);
        return new(
            license.Id,
            license.TargetId,
            license.Target.ToString(),
            license.Status.ToString(),
            license.ProofName,
            license.ContentType,
            license.ProofLength,
            license.HasProof,
            license.ProofExceptionReason,
            license.SubmittedAt,
            license.ValidFrom,
            license.ValidUntil,
            license.ReviewedBy,
            license.ReviewedAt,
            license.RejectionReason,
            license.Version);
    }
}
