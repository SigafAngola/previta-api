namespace Previta.Domain.Identity;

/// <summary>
/// Códigos de permissão estáveis (RBAC). Os papéis agrupam permissões; o código verifica sempre a permissão,
/// nunca o nome do papel. ABAC (tenant, âmbito de empresa, finalidade, estado) é verificado à parte.
/// </summary>
public static class Permissions
{
    // Plataforma (só equipa PREVITA, fora de qualquer tenant).
    public const string PlatformTenantsManage = "platform.tenants.manage";

    /// <summary>Tabela de preços, adesões das empresas e aumento do limite de colaboradores.</summary>
    public const string PlatformBillingManage = "platform.billing.manage";

    // Identidade dentro do tenant.
    public const string MembersRead = "identity.members.read";
    public const string MembersManage = "identity.members.manage";

    // Organização.
    public const string CompaniesRead = "org.companies.read";
    public const string CompaniesManage = "org.companies.manage";

    // Suporte (tickets). Abrir e acompanhar os próprios tickets; gerir os do tenant; gerir os de todos os tenants
    // (equipa PREVITA); ver tickets marcados na área clínica. Nenhuma destas dá acesso a dados clínicos.
    public const string SupportTicketsCreate = "support.tickets.create";
    public const string SupportTicketsManage = "support.tickets.manage";
    public const string SupportTicketsManageAll = "support.tickets.manage_all";
    public const string SupportTicketsClinicalArea = "support.tickets.clinical_area";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        PlatformTenantsManage,
        PlatformBillingManage,
        MembersRead,
        MembersManage,
        CompaniesRead,
        CompaniesManage,
        SupportTicketsCreate,
        SupportTicketsManage,
        SupportTicketsManageAll,
        SupportTicketsClinicalArea,
    };
}
