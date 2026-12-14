using Previta.Application.Common;
using Previta.Domain.Clinical.Staff;
using Previta.Domain.Identity;

namespace Previta.Application.Clinical.Staff.Ports;

/// <summary>
/// Corpo clínico do tenant activo: as memberships com papel clínico (médico, enfermeiro, técnico de laboratório)
/// e o registo profissional de cada uma, quando existe.
/// </summary>
public interface IClinicalStaffRepository
{
    Task<PagedResult<ClinicalStaffDto>> ListAsync(ClinicalStaffFilter filter, PageRequest page, CancellationToken cancellationToken);

    /// <summary>O profissional, se o utilizador tiver um papel clínico neste tenant (activo ou revogado).</summary>
    Task<ClinicalStaffDto?> FindAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Registo profissional para alterar (seguido pelo contexto).</summary>
    Task<ClinicalProfessional?> GetProfileAsync(Guid userId, CancellationToken cancellationToken);

    Task<bool> LicenseTakenAsync(string licenseNumber, Guid? exceptUserId, CancellationToken cancellationToken);

    void Add(ClinicalProfessional professional);
}

/// <param name="Role">Papel clínico; nulo = todos.</param>
/// <param name="Status">Estado da membership; nulo = todos.</param>
/// <param name="Registered">Com (true) ou sem (false) cédula registada; nulo = todos.</param>
public sealed record ClinicalStaffFilter(string? Role, MembershipStatus? Status, bool? Registered);

public static class ClinicalStaffSorting
{
    public const string DisplayName = "displayName";
    public const string CreatedAt = "createdAt";
    public const string ExamsCompleted = "examsCompleted";

    public static readonly SortOptions Options = new(new HashSet<string>(StringComparer.Ordinal) { DisplayName, CreatedAt, ExamsCompleted }, DisplayName);
}
