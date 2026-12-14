using FluentValidation;
using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Clinical.Staff.Ports;
using Previta.Application.Common;
using Previta.Application.Identity;
using Previta.Application.Security;
using Previta.Domain.Clinical.Staff;
using Previta.Domain.Common;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Staff.RegisterClinicalProfessional;

/// <summary>
/// Regista um médico, enfermeiro ou técnico de laboratório: cria a conta (ou usa a existente), dá-lhe o papel
/// clínico em toda a organização (sem âmbito de empresas) e guarda a cédula profissional. Só o administrador.
/// </summary>
public sealed record RegisterClinicalProfessionalCommand(
    string? Email,
    string? DisplayName,
    string? InitialPassword,
    string? Role,
    string? LicenseNumber,
    string? Specialty,
    string? Phone) : ICommand<ClinicalStaffDto>, IMemberRegistration, IAuditedRequest
{
    public const string Action = "clinical.staff_register";

    IReadOnlyList<string>? IMemberRegistration.Roles => Role is null ? null : [Role.Trim().ToUpperInvariant()];

    IReadOnlyList<Guid>? IMemberRegistration.CompanyScope => [];

    string IAuditedRequest.AuditAction => Action;
}

internal sealed class RegisterClinicalProfessionalCommandValidator : MemberRegistrationValidator<RegisterClinicalProfessionalCommand>
{
    public RegisterClinicalProfessionalCommandValidator(AuthOptions options)
        : base(options)
    {
        RuleFor(c => c.Role).Must(r => r is not null && Roles.Clinical.Contains(r.Trim().ToUpperInvariant()))
            .WithMessage("O papel tem de ser OCCUPATIONAL_DOCTOR, NURSE ou LABORATORY_TECHNICIAN.");
        RuleFor(c => c.LicenseNumber).NotEmpty().MaximumLength(ClinicalProfessional.LicenseMaxLength);
        RuleFor(c => c.Specialty).MaximumLength(ClinicalProfessional.SpecialtyMaxLength);
        RuleFor(c => c.Phone).MaximumLength(ClinicalProfessional.PhoneMaxLength);
    }
}

internal sealed class RegisterClinicalProfessionalCommandAuthorizer(AccessControl access)
    : TenantPermissionAuthorizer<RegisterClinicalProfessionalCommand>(access, Permissions.ClinicalStaffManage);

internal sealed class RegisterClinicalProfessionalCommandHandler(
    ITenantContext context,
    AccessControl access,
    MemberEnrollment enrollment,
    IClinicalStaffRepository staff,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<RegisterClinicalProfessionalCommand, ClinicalStaffDto>
{
    public async Task<UseCaseResult<ClinicalStaffDto>> HandleAsync(RegisterClinicalProfessionalCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (context.TenantId is not { } tenantId)
        {
            return AccessErrors.TenantRequired;
        }

        // Papéis clínicos dão acesso a dados de saúde: só quem vê toda a organização os atribui.
        if (access.IsScoped)
        {
            return IdentityErrors.ClinicalRoleAdminOnly;
        }

        // Valida a cédula antes de criar a conta, para não deixar um membro sem registo por um conflito evitável.
        var license = ClinicalProfessional.NormalizeLicense(request.LicenseNumber);
        if (license is null)
        {
            return ClinicalStaffErrors.LicenseInvalid;
        }

        if (await staff.LicenseTakenAsync(license, null, cancellationToken))
        {
            return ClinicalStaffErrors.LicenseTaken;
        }

        var member = await enrollment.EnrollAsync(tenantId, request, [], cancellationToken);
        if (!member.IsSuccess)
        {
            return member.Error!;
        }

        var professional = ClinicalProfessional.Create(tenantId, member.Value!.UserId, license, request.Specialty, request.Phone, clock.GetUtcNow());
        if (professional.IsFailure)
        {
            return professional.Error;
        }

        staff.Add(professional.Value);
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return ClinicalStaffErrors.LicenseTaken;
        }

        await audit.WriteAsync(
            new AuditEntry(RegisterClinicalProfessionalCommand.Action, AuditOutcomes.Success, tenantId, context.UserId, "clinical_professional", member.Value.UserId),
            cancellationToken);
        return UseCaseResult<ClinicalStaffDto>.Success((await staff.FindAsync(member.Value.UserId, cancellationToken))!);
    }
}
