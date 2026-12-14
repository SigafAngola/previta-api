using Previta.Domain.Common;
using Previta.Domain.Identity;

namespace Previta.Domain.Clinical.Staff;

/// <summary>
/// Registo profissional de um membro do corpo clínico (médico, enfermeiro, técnico de laboratório): a cédula
/// (nº de inscrição na Ordem dos Médicos ou dos Enfermeiros de Angola), a especialidade e o contacto. O acesso
/// vem da membership; isto é o que identifica o profissional que realiza o exame e assina a ficha de aptidão.
/// Um por utilizador em cada organização.
/// </summary>
public sealed class ClinicalProfessional : ITenantOwned
{
    public const int LicenseMaxLength = 40;
    public const int SpecialtyMaxLength = 120;
    public const int PhoneMaxLength = 30;

    private ClinicalProfessional()
    {
        LicenseNumber = string.Empty;
    }

    public Guid TenantId { get; private set; }

    public Guid UserId { get; private set; }

    /// <summary>Cédula profissional, única na organização.</summary>
    public string LicenseNumber { get; private set; }

    public string? Specialty { get; private set; }

    public string? Phone { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Result<ClinicalProfessional> Create(Guid tenantId, Guid userId, string? licenseNumber, string? specialty, string? phone, DateTimeOffset now)
    {
        if (tenantId == Guid.Empty || userId == Guid.Empty)
        {
            throw new ArgumentException("O tenant e o utilizador são obrigatórios.");
        }

        var professional = new ClinicalProfessional { TenantId = tenantId, UserId = userId, CreatedAt = now };
        var updated = professional.Update(licenseNumber, specialty, phone, now);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        return professional;
    }

    public Result Update(string? licenseNumber, string? specialty, string? phone, DateTimeOffset now)
    {
        var license = NormalizeLicense(licenseNumber);
        if (license is null)
        {
            return Result.Failure(ClinicalStaffErrors.LicenseInvalid);
        }

        var cleanSpecialty = Optional(specialty);
        if (cleanSpecialty?.Length > SpecialtyMaxLength)
        {
            return Result.Failure(ClinicalStaffErrors.SpecialtyInvalid);
        }

        var cleanPhone = Optional(phone);
        if (cleanPhone is not null && (cleanPhone.Length > PhoneMaxLength || !cleanPhone.All(c => char.IsDigit(c) || c is '+' or ' ' or '-' or '(' or ')')))
        {
            return Result.Failure(ClinicalStaffErrors.PhoneInvalid);
        }

        LicenseNumber = license;
        Specialty = cleanSpecialty;
        Phone = cleanPhone;
        UpdatedAt = now;
        return Result.Success();
    }

    /// <summary>Cédula sem espaços nas pontas e em maiúsculas (comparação sem ambiguidades); nula se inválida.</summary>
    public static string? NormalizeLicense(string? licenseNumber)
    {
        var value = licenseNumber?.Trim().ToUpperInvariant();
        return string.IsNullOrEmpty(value) || value.Length > LicenseMaxLength ? null : value;
    }

    /// <summary>O papel clínico principal de uma membership (médico antes de enfermeiro antes de técnico).</summary>
    public static string? ClinicalRoleOf(IEnumerable<string> roles)
    {
        ArgumentNullException.ThrowIfNull(roles);
        var set = roles.ToHashSet(StringComparer.Ordinal);
        return new[] { Roles.OccupationalDoctor, Roles.Nurse, Roles.LaboratoryTechnician }.FirstOrDefault(set.Contains);
    }

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public static class ClinicalStaffErrors
{
    public static readonly Error LicenseInvalid =
        Error.Validation("CLINICAL.STAFF.LICENSE_INVALID", "A cédula profissional é obrigatória e tem no máximo 40 caracteres.");

    public static readonly Error SpecialtyInvalid =
        Error.Validation("CLINICAL.STAFF.SPECIALTY_INVALID", "A especialidade tem no máximo 120 caracteres.");

    public static readonly Error PhoneInvalid =
        Error.Validation("CLINICAL.STAFF.PHONE_INVALID", "Telefone inválido: só algarismos, espaços, +, - e parênteses (até 30).");

    public static readonly Error RoleInvalid =
        Error.Validation("CLINICAL.STAFF.ROLE_INVALID", "O papel tem de ser OCCUPATIONAL_DOCTOR, NURSE ou LABORATORY_TECHNICIAN.");

    public static readonly Error LicenseTaken =
        Error.Conflict("CLINICAL.STAFF.LICENSE_TAKEN", "Já existe um profissional com esta cédula na organização.");

    public static readonly Error NotFound =
        Error.NotFound("CLINICAL.STAFF.NOT_FOUND", "Profissional do corpo clínico não encontrado.");
}
