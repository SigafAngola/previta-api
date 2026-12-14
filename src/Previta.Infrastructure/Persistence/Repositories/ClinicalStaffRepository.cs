using Microsoft.EntityFrameworkCore;
using Previta.Application.Clinical.Staff;
using Previta.Application.Clinical.Staff.Ports;
using Previta.Application.Common;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Clinical.Staff;
using Previta.Domain.Identity;

namespace Previta.Infrastructure.Persistence.Repositories;

/// <summary>Corpo clínico no tenant activo (filtro global e RLS): memberships com papel clínico e o registo profissional.</summary>
internal sealed class ClinicalStaffRepository(PrevitaDbContext db) : IClinicalStaffRepository
{
    private static readonly string[] ClinicalRoles = [.. Roles.Clinical];

    public async Task<PagedResult<ClinicalStaffDto>> ListAsync(ClinicalStaffFilter filter, PageRequest page, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentNullException.ThrowIfNull(page);

        var rows = Rows();
        if (filter.Role is { } role)
        {
            rows = rows.Where(r => EF.Property<string[]>(r.Membership, "_roles").Contains(role));
        }

        if (filter.Status is { } status)
        {
            rows = rows.Where(r => r.Membership.Status == status);
        }

        if (filter.Registered is { } registered)
        {
            rows = registered ? rows.Where(r => r.Profile != null) : rows.Where(r => r.Profile == null);
        }

        if (page.Search is { } search)
        {
            var pattern = QueryableExtensions.ContainsPattern(search);
            rows = rows.Where(r => EF.Functions.ILike(r.DisplayName, pattern)
                || EF.Functions.ILike((string)(object)r.Email, pattern)
                || (r.Profile != null && EF.Functions.ILike(r.Profile.LicenseNumber, pattern)));
        }

        var descending = page.Sort.Descending;
        var sorted = page.Sort.Field switch
        {
            ClinicalStaffSorting.CreatedAt => descending ? rows.OrderByDescending(r => r.Membership.CreatedAt) : rows.OrderBy(r => r.Membership.CreatedAt),
            ClinicalStaffSorting.ExamsCompleted => descending ? rows.OrderByDescending(r => r.ExamsCompleted) : rows.OrderBy(r => r.ExamsCompleted),
            _ => descending ? rows.OrderByDescending(r => r.DisplayName) : rows.OrderBy(r => r.DisplayName),
        };

        var result = await sorted.ThenBy(r => r.Membership.Id).ToPagedAsync(page, cancellationToken);
        return result.Map(ToDto);
    }

    public async Task<ClinicalStaffDto?> FindAsync(Guid userId, CancellationToken cancellationToken)
    {
        var row = await Rows().Where(r => r.Membership.UserId == userId)
            .OrderBy(r => r.Membership.Status)
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : ToDto(row);
    }

    public Task<ClinicalProfessional?> GetProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        db.ClinicalProfessionals.FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

    public Task<bool> LicenseTakenAsync(string licenseNumber, Guid? exceptUserId, CancellationToken cancellationToken) =>
        db.ClinicalProfessionals.AnyAsync(p => p.LicenseNumber == licenseNumber && p.UserId != exceptUserId, cancellationToken);

    public void Add(ClinicalProfessional professional) => db.ClinicalProfessionals.Add(professional);

    private IQueryable<StaffRow> Rows() =>
        from m in db.Memberships.AsNoTracking()
        join u in db.Users.AsNoTracking() on m.UserId equals u.Id
        join p in db.ClinicalProfessionals.AsNoTracking() on m.UserId equals p.UserId into profiles
        from p in profiles.DefaultIfEmpty()
        where EF.Property<string[]>(m, "_roles").Any(r => ClinicalRoles.Contains(r))
        select new StaffRow
        {
            Membership = m,
            Email = u.Email,
            DisplayName = u.DisplayName,
            Profile = p,
            ExamsCompleted = db.OccupationalExams.Count(e => e.ExaminedBy == m.UserId && e.Status == ExamStatus.Completed),
        };

    private static ClinicalStaffDto ToDto(StaffRow r) =>
        new(
            r.Membership.UserId,
            r.Membership.Id,
            r.DisplayName,
            r.Email.Value,
            ClinicalProfessional.ClinicalRoleOf(r.Membership.Roles) ?? Roles.OccupationalDoctor,
            r.Membership.Roles,
            r.Membership.Status.ToString(),
            r.Profile?.LicenseNumber,
            r.Profile?.Specialty,
            r.Profile?.Phone,
            r.Profile is not null,
            r.ExamsCompleted,
            r.Membership.CreatedAt);

    private sealed class StaffRow
    {
        public required Membership Membership { get; init; }

        public required EmailAddress Email { get; init; }

        public required string DisplayName { get; init; }

        public ClinicalProfessional? Profile { get; init; }

        public int ExamsCompleted { get; init; }
    }
}
