namespace Previta.Domain.Identity;

/// <summary>
/// Papéis do Documento Mestre e as permissões de cada um. Os de plataforma são da equipa PREVITA e ficam no
/// utilizador; os de organização ficam na membership (um por membership).
/// <list type="bullet">
/// <item><see cref="TenantAdmin"/>: toda a organização. Sem âmbito de empresas.</item>
/// <item><see cref="CompanyAdmin"/>: só as empresas do seu âmbito (obrigatório), onde gere membros e trabalhadores.</item>
/// <item><see cref="HrManager"/>, <see cref="Receptionist"/>, <see cref="OccupationalTechnician"/>, <see cref="Auditor"/>:
/// gestão e consulta sem dados de saúde (vêem a agenda e a aptidão, nunca resultados nem notas).</item>
/// <item><see cref="OccupationalDoctor"/>, <see cref="Nurse"/>, <see cref="LaboratoryTechnician"/>: equipa clínica
/// (ADR-025). Só eles vêem dados de saúde, e só um <see cref="TenantAdmin"/> os atribui.</item>
/// <item><see cref="Employee"/>: o próprio trabalhador; só abre tickets de suporte até existir o portal do trabalhador.</item>
/// </list>
/// O código verifica sempre a permissão, nunca o nome do papel; o âmbito de empresas (ABAC) é verificado à parte.
/// </summary>
public static class Roles
{
    public const string PlatformSuperAdmin = "PLATFORM_SUPER_ADMIN";
    public const string PlatformSupport = "PLATFORM_SUPPORT";
    public const string TenantAdmin = "TENANT_ADMIN";
    public const string CompanyAdmin = "COMPANY_ADMIN";
    public const string HrManager = "HR_MANAGER";
    public const string OccupationalDoctor = "OCCUPATIONAL_DOCTOR";
    public const string Nurse = "NURSE";
    public const string OccupationalTechnician = "OCCUPATIONAL_TECHNICIAN";
    public const string Receptionist = "RECEPTIONIST";
    public const string LaboratoryTechnician = "LABORATORY_TECHNICIAN";
    public const string Employee = "EMPLOYEE";
    public const string Auditor = "AUDITOR";

    /// <summary>Papéis da equipa clínica: só um TENANT_ADMIN os atribui (quem gere poucas empresas não cria acesso a dados de saúde).</summary>
    public static readonly IReadOnlySet<string> Clinical =
        new HashSet<string>(StringComparer.Ordinal) { OccupationalDoctor, Nurse, LaboratoryTechnician };

    /// <summary>Papéis de organização, pela ordem em que aparecem (estatísticas, filtros).</summary>
    public static readonly IReadOnlyList<string> Ordered =
    [
        TenantAdmin,
        CompanyAdmin,
        HrManager,
        OccupationalDoctor,
        Nurse,
        OccupationalTechnician,
        Receptionist,
        LaboratoryTechnician,
        Employee,
        Auditor,
    ];

    /// <summary>Papéis de plataforma: atribuídos ao utilizador, nunca a uma membership de tenant.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Platform =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [PlatformSuperAdmin] = Set(
                Permissions.PlatformTenantsManage,
                Permissions.PlatformBillingManage,
                Permissions.SupportTicketsManageAll,
                Permissions.SupportTicketsClinicalArea),

            // Responde a tickets de suporte de todos os tenants: só ao ticket, nunca aos dados que ele refere.
            [PlatformSupport] = Set(Permissions.SupportTicketsManageAll, Permissions.SupportTicketsClinicalArea),
        };

    /// <summary>Papéis atribuíveis numa membership de tenant.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Tenant =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [TenantAdmin] = Set(
                Permissions.OrganizationManage,
                Permissions.MembersRead,
                Permissions.MembersManage,
                Permissions.CompaniesRead,
                Permissions.CompaniesManage,
                Permissions.CompanyLimitsManage,
                Permissions.WorkersRead,
                Permissions.WorkersManage,
                Permissions.SupportRead,
                Permissions.SupportTicketsCreate,
                Permissions.SupportTicketsManage,
                Permissions.SupportTicketsClinicalArea,
                Permissions.BillingManage,
                Permissions.ClinicalExamsRead,
                Permissions.ClinicalExamsManage,
                Permissions.ClinicalExamsSchedule,
                Permissions.ClinicalCatalogManage,
                Permissions.ClinicalStaffRead,
                Permissions.ClinicalStaffManage),
            [CompanyAdmin] = Set(
                Permissions.MembersRead,
                Permissions.MembersManage,
                Permissions.CompaniesRead,
                Permissions.CompaniesManage,
                Permissions.WorkersRead,
                Permissions.WorkersManage,
                Permissions.SupportTicketsCreate,
                Permissions.SupportTicketsManage,
                Permissions.ClinicalExamsRead,
                Permissions.ClinicalExamsManage),
            [HrManager] = Set(
                Permissions.CompaniesRead,
                Permissions.WorkersRead,
                Permissions.WorkersManage,
                Permissions.SupportTicketsCreate,
                Permissions.SupportTicketsManage,
                Permissions.ClinicalExamsRead,
                Permissions.ClinicalExamsManage),
            [OccupationalDoctor] = Set(
                Permissions.CompaniesRead,
                Permissions.WorkersRead,
                Permissions.SupportTicketsCreate,
                Permissions.ClinicalExamsRead,
                Permissions.ClinicalExamsManage,
                Permissions.ClinicalExamsSchedule,
                Permissions.ClinicalResultsWrite,
                Permissions.ClinicalRecordsRead,
                Permissions.ClinicalAptitudeIssue,
                Permissions.ClinicalCatalogManage,
                Permissions.ClinicalStaffRead),
            [Nurse] = Set(
                Permissions.CompaniesRead,
                Permissions.WorkersRead,
                Permissions.SupportTicketsCreate,
                Permissions.ClinicalExamsRead,
                Permissions.ClinicalExamsManage,
                Permissions.ClinicalExamsSchedule,
                Permissions.ClinicalResultsWrite,
                Permissions.ClinicalRecordsRead,
                Permissions.ClinicalStaffRead),
            [OccupationalTechnician] = Set(
                Permissions.CompaniesRead,
                Permissions.WorkersRead,
                Permissions.SupportTicketsCreate,
                Permissions.ClinicalExamsRead),
            [Receptionist] = Set(
                Permissions.CompaniesRead,
                Permissions.WorkersRead,
                Permissions.SupportTicketsCreate,
                Permissions.ClinicalExamsRead,
                Permissions.ClinicalExamsManage,
                Permissions.ClinicalExamsSchedule,
                Permissions.ClinicalStaffRead),

            // Todo o corpo clínico pede, marca e realiza exames; só o médico emite a aptidão.
            [LaboratoryTechnician] = Set(
                Permissions.CompaniesRead,
                Permissions.WorkersRead,
                Permissions.SupportTicketsCreate,
                Permissions.ClinicalExamsRead,
                Permissions.ClinicalExamsManage,
                Permissions.ClinicalExamsSchedule,
                Permissions.ClinicalResultsWrite,
                Permissions.ClinicalRecordsRead,
                Permissions.ClinicalStaffRead),
            [Employee] = Set(Permissions.SupportTicketsCreate),
            [Auditor] = Set(
                Permissions.CompaniesRead,
                Permissions.WorkersRead,
                Permissions.MembersRead,
                Permissions.SupportTicketsCreate,
                Permissions.ClinicalExamsRead),
        };

    public static IReadOnlySet<string> PermissionsFor(IEnumerable<string> roles, IReadOnlyDictionary<string, IReadOnlySet<string>> catalog)
    {
        ArgumentNullException.ThrowIfNull(roles);
        ArgumentNullException.ThrowIfNull(catalog);

        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var role in roles)
        {
            if (catalog.TryGetValue(role, out var permissions))
            {
                result.UnionWith(permissions);
            }
        }

        return result;
    }

    private static HashSet<string> Set(params string[] permissions) => new(permissions, StringComparer.Ordinal);
}
