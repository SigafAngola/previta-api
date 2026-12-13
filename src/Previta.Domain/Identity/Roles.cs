namespace Previta.Domain.Identity;

/// <summary>
/// Papéis iniciais do Documento Mestre e as permissões que cada um recebe por omissão.
/// Nesta fase o catálogo vive no código; passa a ser configurável por tenant numa fase seguinte.
/// Papéis sem permissões ainda ganham-nas quando os respectivos módulos existirem.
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

    /// <summary>Papéis de plataforma: atribuídos ao utilizador, nunca a uma membership de tenant.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Platform =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [PlatformSuperAdmin] = Set(Permissions.PlatformTenantsManage, Permissions.PlatformBillingManage, Permissions.SupportTicketsManageAll, Permissions.SupportTicketsClinicalArea),

            // Suporte não tem acesso a dados de tenants por omissão; o acesso just-in-time chega numa fase seguinte.
            // Responde a tickets de suporte de todos os tenants: só ao ticket, nunca aos dados que ele refere.
            [PlatformSupport] = Set(Permissions.SupportTicketsManageAll, Permissions.SupportTicketsClinicalArea),
        };

    /// <summary>Papéis atribuíveis numa membership de tenant.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> Tenant =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            [TenantAdmin] = Set(Permissions.MembersRead, Permissions.MembersManage, Permissions.CompaniesRead, Permissions.CompaniesManage, Permissions.SupportTicketsCreate, Permissions.SupportTicketsManage, Permissions.SupportTicketsClinicalArea),
            [CompanyAdmin] = Set(Permissions.CompaniesRead, Permissions.MembersRead, Permissions.SupportTicketsCreate, Permissions.SupportTicketsManage),
            [HrManager] = Set(Permissions.CompaniesRead, Permissions.SupportTicketsCreate, Permissions.SupportTicketsManage),
            [OccupationalDoctor] = Set(Permissions.CompaniesRead, Permissions.SupportTicketsCreate),
            [Nurse] = Set(Permissions.CompaniesRead, Permissions.SupportTicketsCreate),
            [OccupationalTechnician] = Set(Permissions.CompaniesRead, Permissions.SupportTicketsCreate),
            [Receptionist] = Set(Permissions.CompaniesRead, Permissions.SupportTicketsCreate),
            [LaboratoryTechnician] = Set(Permissions.SupportTicketsCreate),
            [Employee] = Set(Permissions.SupportTicketsCreate),
            [Auditor] = Set(Permissions.CompaniesRead, Permissions.MembersRead, Permissions.SupportTicketsCreate),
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
