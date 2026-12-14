namespace Previta.Domain.Identity;

/// <summary>
/// Códigos de permissão estáveis (RBAC). Os papéis agrupam permissões; o código verifica sempre a permissão,
/// nunca o nome do papel. ABAC (tenant, âmbito de empresa, estado) é verificado à parte.
/// </summary>
public static class Permissions
{
    // Plataforma (equipa PREVITA).
    public const string PlatformTenantsManage = "platform.tenants.manage";

    /// <summary>Tabela de preços, adesões das empresas e aumento do limite de colaboradores.</summary>
    public const string PlatformBillingManage = "platform.billing.manage";

    // Organização (o próprio tenant).
    public const string OrganizationManage = "org.organization.manage";

    // Identidade dentro do tenant.
    public const string MembersRead = "identity.members.read";
    public const string MembersManage = "identity.members.manage";

    // Empresas clientes.
    public const string CompaniesRead = "org.companies.read";
    public const string CompaniesManage = "org.companies.manage";

    /// <summary>Definir limites de uma empresa (ex.: máximo de trabalhadores). Só administradores.</summary>
    public const string CompanyLimitsManage = "org.companies.limits.manage";

    // Trabalhadores das empresas.
    public const string WorkersRead = "org.workers.read";
    public const string WorkersManage = "org.workers.manage";

    /// <summary>Consultar os erros da organização pela referência, para dar assistência. Só administradores.</summary>
    public const string SupportRead = "org.support.read";

    // Suporte (tickets). Abrir e acompanhar os próprios tickets; gerir os do tenant; gerir os de todos os tenants
    // (equipa PREVITA); ver tickets marcados na área clínica. Nenhuma destas dá acesso a dados clínicos.
    public const string SupportTicketsCreate = "support.tickets.create";
    public const string SupportTicketsManage = "support.tickets.manage";
    public const string SupportTicketsManageAll = "support.tickets.manage_all";
    public const string SupportTicketsClinicalArea = "support.tickets.clinical_area";

    /// <summary>Submeter comprovativos e gerir licenças de organizações e empresas.</summary>
    public const string BillingManage = "billing.licenses.manage";

    // Medicina do trabalho (ADR-025). A separação entre o que a entidade empregadora vê (agenda, estado,
    // aptidão) e os dados de saúde (resultados, notas clínicas) é feita por ClinicalRecordsRead.

    /// <summary>Ver exames: agenda, estado, aptidão, restrições e validade. Sem dados clínicos.</summary>
    public const string ClinicalExamsRead = "clinical.exams.read";

    /// <summary>
    /// Pedir exames (sem data), cancelar o pedido e escolher os exames complementares. A empresa cliente (RH,
    /// administrador da empresa) pede; quem marca é a prestadora (<see cref="ClinicalExamsSchedule"/>).
    /// </summary>
    public const string ClinicalExamsManage = "clinical.exams.manage";

    /// <summary>
    /// Marcar e remarcar exames (data e hora), com ou sem pedido prévio. Só a prestadora (clínica). A empresa
    /// cliente vê a marcação na lista de exames dos seus trabalhadores (<see cref="ClinicalExamsRead"/>).
    /// </summary>
    public const string ClinicalExamsSchedule = "clinical.exams.schedule";

    /// <summary>Registar resultados dos exames complementares.</summary>
    public const string ClinicalResultsWrite = "clinical.results.write";

    /// <summary>Ver dados de saúde: resultados dos exames complementares e notas clínicas.</summary>
    public const string ClinicalRecordsRead = "clinical.records.read";

    /// <summary>Concluir o exame e emitir a aptidão. Só o médico do trabalho.</summary>
    public const string ClinicalAptitudeIssue = "clinical.aptitude.issue";

    /// <summary>Gerir o catálogo de exames complementares.</summary>
    public const string ClinicalCatalogManage = "clinical.catalog.manage";

    /// <summary>Ver o corpo clínico (médicos, enfermeiros, técnicos de laboratório) e o seu registo profissional.</summary>
    public const string ClinicalStaffRead = "clinical.staff.read";

    /// <summary>
    /// Registar médicos, enfermeiros e técnicos de laboratório (conta, papel e cédula profissional). Só o
    /// administrador da organização: estes papéis dão acesso a dados de saúde.
    /// </summary>
    public const string ClinicalStaffManage = "clinical.staff.manage";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        PlatformTenantsManage,
        PlatformBillingManage,
        OrganizationManage,
        MembersRead,
        MembersManage,
        CompaniesRead,
        CompaniesManage,
        CompanyLimitsManage,
        WorkersRead,
        WorkersManage,
        SupportRead,
        SupportTicketsCreate,
        SupportTicketsManage,
        SupportTicketsManageAll,
        SupportTicketsClinicalArea,
        BillingManage,
        ClinicalExamsRead,
        ClinicalExamsManage,
        ClinicalExamsSchedule,
        ClinicalResultsWrite,
        ClinicalRecordsRead,
        ClinicalAptitudeIssue,
        ClinicalCatalogManage,
        ClinicalStaffRead,
        ClinicalStaffManage,
    };
}
