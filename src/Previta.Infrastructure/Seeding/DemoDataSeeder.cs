using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Previta.Application.Identity;
using Previta.Application.Security;
using Previta.Domain.Common;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Platform.Billing;
using Previta.Domain.Platform.Tenants;
using Previta.Domain.Support.Tickets;
using Previta.Infrastructure.Persistence;

namespace Previta.Infrastructure.Seeding;

/// <summary>
/// Dados de demonstração para a equipa de frontend: dois tenants, empresas, utilizadores com vários papéis e tickets.
/// Corre no migrator quando <c>Seed:DemoData</c> = true (nunca em Production). Idempotente: se o tenant
/// <see cref="TenantACode"/> já existir, não faz nada. Todos os utilizadores usam a password <c>Seed:DemoPassword</c>.
/// <para>
/// Cada tenant é gravado num scope próprio com o tenant activo no contexto, para que o RLS aceite as linhas.
/// </para>
/// </summary>
public sealed partial class DemoDataSeeder(IServiceScopeFactory scopes, IPasswordHasher passwords, AuthOptions options, TimeProvider clock, ILogger<DemoDataSeeder> logger)
{
    public const string TenantACode = "clinica-demo";
    public const string TenantBCode = "saude-laboral-demo";
    public const string EmailDomain = "demo.previta.local";

    public async Task SeedAsync(string? password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < options.MinPasswordLength)
        {
            throw new InvalidOperationException($"Seed:DemoPassword é obrigatória e tem de ter pelo menos {options.MinPasswordLength} caracteres.");
        }

        var tenantA = Guid.CreateVersion7();
        var tenantB = Guid.CreateVersion7();
        var hash = passwords.Hash(password);
        var users = new Dictionary<string, User>(StringComparer.Ordinal);

        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
            var code = TenantCode.Create(TenantACode).Value;
            if (await db.Tenants.AnyAsync(t => t.Code == code, cancellationToken))
            {
                LogExists(logger);
                return;
            }

            db.Tenants.Add(Tenant.Create(tenantA, "Clínica Demo SHST", TenantACode).Value);
            db.Tenants.Add(Tenant.Create(tenantB, "Saúde Laboral Demo", TenantBCode).Value);

            foreach (var (local, name) in new[]
            {
                ("admin", "Ana Admin (Clínica Demo)"),
                ("rh", "Rui RH (Construções Kwanza)"),
                ("medico", "Dra. Marta Médica"),
                ("enfermeiro", "Elias Enfermeiro"),
                ("colaborador", "Carla Colaboradora"),
                ("multi", "Mário Multi-tenant"),
                ("admin-b", "Beatriz Admin (Saúde Laboral)"),
                ("suporte", "Sofia Suporte PREVITA"),
            })
            {
                var user = User.Create(Guid.CreateVersion7(), $"{local}@{EmailDomain}", name, hash).Value;
                users[local] = user;
                db.Users.Add(user);
            }

            users["suporte"].GrantPlatformRole(Roles.PlatformSupport);

            // Tabela de preços de demonstração (adesão 200 000 Kz + 1 500 Kz por colaborador), só se ainda não houver.
            if (!await db.BillingPrices.AnyAsync(cancellationToken))
            {
                db.BillingPrices.Add(Valid(BillingPrice.Create(Guid.CreateVersion7(), 200_000m, 1_500m, clock.GetUtcNow().AddDays(-1), "Tabela de demonstração")));
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        await SeedTenantAAsync(tenantA, users, cancellationToken);
        await SeedTenantBAsync(tenantB, users, cancellationToken);
        LogCreated(logger, users.Count);
    }

    private async Task SeedTenantAAsync(Guid tenantId, Dictionary<string, User> users, CancellationToken cancellationToken)
    {
        await using var scope = CreateTenantScope(tenantId, users["admin"].Id);
        var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();

        var price = await CurrentPriceAsync(db, cancellationToken);
        var kwanza = Company(tenantId, "Construções Kwanza, Lda", "5417000101");
        var petro = Company(tenantId, "Petro Serviços do Lobito, SA", "5417000202");
        var agro = Company(tenantId, "Agro Huambo, Lda", "5417000303");
        var logistica = Company(tenantId, "Logística Benguela, Lda", "5417000404");
        db.Companies.AddRange(kwanza, petro, agro, logistica);
        AddSubscriptions(db, price, (kwanza, 120), (petro, 450), (agro, 60), (logistica, 35));

        db.Memberships.AddRange(
            Member(tenantId, users["admin"], [Roles.TenantAdmin]),
            Member(tenantId, users["rh"], [Roles.HrManager], [kwanza.Id]),
            Member(tenantId, users["medico"], [Roles.OccupationalDoctor]),
            Member(tenantId, users["enfermeiro"], [Roles.Nurse]),
            Member(tenantId, users["colaborador"], [Roles.Employee], [kwanza.Id]),
            Member(tenantId, users["multi"], [Roles.TenantAdmin]));

        var now = clock.GetUtcNow();
        var access = Ticket(tenantId, users["rh"].Id, "Não consigo ver os trabalhadores da Construções Kwanza", TicketCategory.Problem, TicketPriority.High, TicketArea.Workers, kwanza.Id,
            "Desde ontem a lista aparece vazia para a minha conta.", now.AddDays(-2));
        access.AddMessage(users["admin"].Id, TicketAuthorRole.Agent, "Estamos a verificar o âmbito da sua conta. Pode confirmar se vê a empresa no menu?", isInternal: false, now.AddDays(-1));
        access.AddMessage(users["admin"].Id, TicketAuthorRole.Agent, "Nota interna: âmbito da membership só tem a Kwanza, está correcto.", isInternal: true, now.AddDays(-1));

        db.SupportTickets.AddRange(
            access,
            Ticket(tenantId, users["colaborador"].Id, "Como actualizo o meu número de telefone?", TicketCategory.Question, TicketPriority.Low, TicketArea.Account, null,
                "Mudei de número e quero receber as notificações no novo.", now.AddHours(-5)),
            Ticket(tenantId, users["medico"].Id, "Sugestão: filtro por tipo de exame", TicketCategory.FeatureRequest, TicketPriority.Normal, TicketArea.Scheduling, null,
                "Seria útil filtrar as marcações por exame periódico, admissão ou regresso ao trabalho.", now.AddHours(-1)));

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedTenantBAsync(Guid tenantId, Dictionary<string, User> users, CancellationToken cancellationToken)
    {
        await using var scope = CreateTenantScope(tenantId, users["admin-b"].Id);
        var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();

        var price = await CurrentPriceAsync(db, cancellationToken);
        var pescas = Company(tenantId, "Pescas do Namibe, Lda", "5417000505");
        var diamantes = Company(tenantId, "Diamantes Lunda Serviços, SA", "5417000606");
        db.Companies.AddRange(pescas, diamantes);
        AddSubscriptions(db, price, (pescas, 80), (diamantes, 300));

        db.Memberships.AddRange(
            Member(tenantId, users["admin-b"], [Roles.TenantAdmin]),
            Member(tenantId, users["multi"], [Roles.HrManager]));

        db.SupportTickets.Add(Ticket(tenantId, users["admin-b"].Id, "Pedido de acesso para nova técnica de SHST", TicketCategory.AccessRequest, TicketPriority.Normal, TicketArea.Account, null,
            "Precisamos de criar a conta da nova técnica de segurança.", clock.GetUtcNow().AddHours(-3)));

        await db.SaveChangesAsync(cancellationToken);
    }

    private AsyncServiceScope CreateTenantScope(Guid tenantId, Guid actorUserId)
    {
        var scope = scopes.CreateAsyncScope();
        if (scope.ServiceProvider.GetRequiredService<ITenantContext>() is not RequestContext context)
        {
            throw new InvalidOperationException("O seed precisa do RequestContext como ITenantContext.");
        }

        context.Initialize(actorUserId, Guid.CreateVersion7(), null, tenantId, null, new HashSet<string>(), []);
        return scope;
    }

    private Task<BillingPrice?> CurrentPriceAsync(PrevitaDbContext db, CancellationToken cancellationToken) =>
        db.BillingPrices.Where(p => p.EffectiveFrom <= clock.GetUtcNow()).OrderByDescending(p => p.EffectiveFrom).FirstOrDefaultAsync(cancellationToken);

    /// <summary>Adesão anual de cada empresa com o limite de colaboradores indicado (sem tabela de preços, não cria).</summary>
    private void AddSubscriptions(PrevitaDbContext db, BillingPrice? price, params (Company Company, int EmployeeLimit)[] companies)
    {
        if (price is null)
        {
            return;
        }

        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        foreach (var (company, limit) in companies)
        {
            db.Subscriptions.Add(Valid(Subscription.Start(Guid.CreateVersion7(), company.TenantId, company.Id, price, limit, today)));
        }
    }

    private static Company Company(Guid tenantId, string name, string taxNumber)
    {
        var domain = taxNumber[^4..];
        return Valid(Previta.Domain.Organization.Companies.Company.Register(
            Guid.CreateVersion7(),
            tenantId,
            new CompanyRegistration(name, taxNumber, $"rh{domain}@{EmailDomain}", "+244 923 000 " + domain[1..], "Luanda, Angola", "Responsável de RH")));
    }

    private static Membership Member(Guid tenantId, User user, string[] roles, Guid[]? scope = null) =>
        Valid(Membership.Create(Guid.CreateVersion7(), tenantId, user.Id, roles, scope ?? []));

    private static SupportTicket Ticket(Guid tenantId, Guid requester, string subject, TicketCategory category, TicketPriority priority, TicketArea area, Guid? resourceId, string body, DateTimeOffset at) =>
        Valid(SupportTicket.Open(Guid.CreateVersion7(), tenantId, requester, subject, category, priority, area, resourceId, body, at));

    private static T Valid<T>(Result<T> result) =>
        result.IsSuccess ? result.Value : throw new InvalidOperationException($"Dados de demonstração inválidos: {result.Error.Code}");

    [LoggerMessage(Level = LogLevel.Information, Message = "Dados de demonstração já existem; nada a fazer")]
    private static partial void LogExists(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Dados de demonstração criados: 2 tenants e {Users} utilizadores")]
    private static partial void LogCreated(ILogger logger, int users);
}
