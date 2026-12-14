using FluentValidation;
using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Clinical.Staff.Ports;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Domain.Clinical.Staff;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Staff.UpdateClinicalProfessional;

/// <summary>
/// Regista ou corrige a cédula profissional, a especialidade e o telefone de quem já tem papel clínico (ex.: um
/// médico adicionado em Membros). Só o administrador.
/// </summary>
public sealed record UpdateClinicalProfessionalCommand(Guid UserId, string? LicenseNumber, string? Specialty, string? Phone)
    : ICommand<ClinicalStaffDto>, IAuditedRequest
{
    public const string Action = "clinical.staff_update";

    string IAuditedRequest.AuditAction => Action;
}

internal sealed class UpdateClinicalProfessionalCommandValidator : AbstractValidator<UpdateClinicalProfessionalCommand>
{
    public UpdateClinicalProfessionalCommandValidator()
    {
        RuleFor(c => c.LicenseNumber).NotEmpty().MaximumLength(ClinicalProfessional.LicenseMaxLength);
        RuleFor(c => c.Specialty).MaximumLength(ClinicalProfessional.SpecialtyMaxLength);
        RuleFor(c => c.Phone).MaximumLength(ClinicalProfessional.PhoneMaxLength);
    }
}

internal sealed class UpdateClinicalProfessionalCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<UpdateClinicalProfessionalCommand>(access, Permissions.ClinicalStaffManage);

internal sealed class UpdateClinicalProfessionalCommandHandler(
    ITenantContext context,
    IClinicalStaffRepository staff,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<UpdateClinicalProfessionalCommand, ClinicalStaffDto>
{
    public async Task<UseCaseResult<ClinicalStaffDto>> HandleAsync(UpdateClinicalProfessionalCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        if (await staff.FindAsync(request.UserId, cancellationToken) is null)
        {
            return ClinicalStaffErrors.NotFound;
        }

        var license = ClinicalProfessional.NormalizeLicense(request.LicenseNumber);
        if (license is null)
        {
            return ClinicalStaffErrors.LicenseInvalid;
        }

        if (await staff.LicenseTakenAsync(license, request.UserId, cancellationToken))
        {
            return ClinicalStaffErrors.LicenseTaken;
        }

        var now = clock.GetUtcNow();
        var profile = await staff.GetProfileAsync(request.UserId, cancellationToken);
        if (profile is null)
        {
            var created = ClinicalProfessional.Create(tenantId, request.UserId, license, request.Specialty, request.Phone, now);
            if (created.IsFailure)
            {
                return created.Error;
            }

            staff.Add(created.Value);
        }
        else
        {
            var updated = profile.Update(license, request.Specialty, request.Phone, now);
            if (updated.IsFailure)
            {
                return updated.Error;
            }
        }

        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ClinicalStaffErrors.LicenseTaken;
        }

        await audit.WriteAsync(
            new AuditEntry(UpdateClinicalProfessionalCommand.Action, AuditOutcomes.Success, tenantId, context.UserId, "clinical_professional", request.UserId),
            cancellationToken);
        return UseCaseResult<ClinicalStaffDto>.Success((await staff.FindAsync(request.UserId, cancellationToken))!);
    }
}
