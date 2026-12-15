using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Previta.Application.Identity;
using Previta.Application.Identity.Ports;
using Previta.Application.Security;
using Previta.Domain.Billing;
using Previta.Domain.Clinical.Exams;
using Previta.Domain.Clinical.ExamTypes;
using Previta.Domain.Clinical.Staff;
using Previta.Domain.Common;
using Previta.Domain.Identity;
using Previta.Domain.Organization.Companies;
using Previta.Domain.Organization.Workers;
using Previta.Domain.Platform.Billing;
using Previta.Domain.Platform.Tenants;
using Previta.Domain.Support.Tickets;
using Previta.Infrastructure.Persistence;

namespace Previta.Infrastructure.Seeding;

/// <summary>
/// Dados de demonstração completos (ver docs/demo/README.md): três organizações (uma activa e grande, uma activa
/// pequena e uma nova, suspensa à espera de licença), empresas com logótipo, adesão e licença, utilizadores com
/// todos os papéis, centenas de trabalhadores, exames em todos os estados (vencidos, a vencer, válidos, marcados,
/// pedidos, cancelados, com resultados parciais) e pedidos de suporte em todos os estados.
/// <para>
/// Corre no migrator quando <c>Seed:DemoData</c> = true (nunca em Production). Idempotente: se o tenant
/// <see cref="TenantACode"/> já existir, não faz nada. Todos os utilizadores usam a password <c>Seed:DemoPassword</c>.
/// Os dados são determinísticos (mesmos nomes e distribuições em cada base nova); as datas são relativas ao dia do seed.
/// </para>
/// <para>Cada tenant é gravado num scope próprio com o tenant activo no contexto, para que o RLS aceite as linhas.</para>
/// </summary>
public sealed partial class DemoDataSeeder(IServiceScopeFactory scopes, IPasswordHasher passwords, AuthOptions options, TimeProvider clock, ILogger<DemoDataSeeder> logger)
{
    public const string TenantACode = "clinica-demo";
    public const string TenantBCode = "saude-laboral-demo";
    public const string TenantCCode = "clinica-nova-demo";
    public const string EmailDomain = "demo.previta.local";

    private const string LicenseReason = "Licença de demonstração (Seed:DemoData).";

    /// <summary>Utilizadores de demonstração: parte local do email e nome a mostrar.</summary>
    private static readonly (string Local, string Name)[] DemoUsers =
    [
        ("plataforma", "Paulo Plataforma (PREVITA)"),
        ("suporte", "Sofia Suporte (PREVITA)"),
        ("admin", "Ana Admin"),
        ("gestor", "Gustavo Gestor"),
        ("rh", "Rui Recursos Humanos"),
        ("medico", "Dra. Marta Médica"),
        ("enfermeiro", "Elias Enfermeiro"),
        ("tecnico", "Tânia Técnica de SHST"),
        ("rececao", "Rita Recepção"),
        ("laboratorio", "Lucas Laboratório"),
        ("colaborador", "Carla Colaboradora"),
        ("auditor", "Augusto Auditor"),
        ("multi", "Mário Multi-organização"),
        ("admin-b", "Beatriz Admin"),
        ("medico-b", "Dr. Bernardo Médico"),
        ("admin-c", "Carlos Admin (organização nova)"),
    ];

    private static readonly string[] MaleNames = ["António", "Manuel", "João", "José", "Domingos", "Francisco", "Pedro", "Paulo", "Mateus", "Adilson", "Edson", "Hélder", "Nelson", "Osvaldo", "Valdemar", "Kiame", "Agostinho", "Bernardo", "Celestino", "Feliciano"];
    private static readonly string[] FemaleNames = ["Maria", "Ana", "Joana", "Luísa", "Teresa", "Esperança", "Fátima", "Rosa", "Isabel", "Domingas", "Celeste", "Madalena", "Yolanda", "Nzinga", "Kiesse", "Wânia", "Albertina", "Graciete", "Helena", "Mariana"];
    private static readonly string[] Surnames = ["dos Santos", "Fernandes", "da Silva", "Pereira", "Neto", "Mendes", "Domingos", "Kiala", "Lourenço", "Cardoso", "Gomes", "Bento", "Sebastião", "Tavares", "Mbala", "Quissanga", "Kassoma", "Chipenda", "Muteka", "Sambo", "Cambuta", "Nzau", "Lemos", "Vieira", "Cassoma", "Manuel", "Paulino", "Tchipilica"];

    /// <summary>Moradas de demonstração (bairro, município e província).</summary>
    private static readonly string[] Addresses =
    [
        "Rua Rainha Ginga, Ingombota, Luanda",
        "Bairro Prenda, Maianga, Luanda",
        "Rua 21 de Janeiro, Talatona, Luanda",
        "Bairro Cazenga, Cazenga, Luanda",
        "Avenida Deolinda Rodrigues, Viana, Luanda",
        "Bairro Golfe 2, Kilamba Kiaxi, Luanda",
        "Rua Sacadura Cabral, Lobito, Benguela",
        "Bairro da Restinga, Lobito, Benguela",
        "Avenida Norton de Matos, Benguela",
        "Bairro Académico, Huambo",
        "Rua Dr. António Agostinho Neto, Lubango, Huíla",
        "Bairro 5 de Abril, Moçâmedes, Namibe",
        "Bairro Dundo, Chitato, Lunda Norte",
        "Rua do Comércio, Saurimo, Lunda Sul",
    ];

    private static readonly string[] Restrictions =
    [
        "Não trabalhar em altura acima de 2 metros até reavaliação.",
        "Uso obrigatório de protecção auricular; evitar exposição a ruído acima de 85 dB sem protecção.",
        "Não conduzir veículos pesados nem operar máquinas de elevação até reavaliação.",
        "Evitar levantamento manual de cargas acima de 15 kg.",
    ];

    private static readonly string[] AlteredResults =
    [
        "Hipoacusia ligeira bilateral aos 4 kHz.",
        "Glicemia 128 mg/dL; repetir em 3 meses.",
        "Acuidade visual 7/10 no olho esquerdo; usar correcção.",
        "Tensão arterial 150/95 mmHg; encaminhado para o médico assistente.",
        "Hemoglobina 10,9 g/dL; anemia ligeira.",
    ];

    /// <summary>Empresa cliente a semear. <c>ClientRequester</c> é quem, do lado da empresa, pede os exames (RH ou administrador da empresa).</summary>
    private sealed record CompanySeed(Company Company, int EmployeeLimit, int Workers, string[] JobTitles, string[] ExtraExams)
    {
        public Guid? ClientRequester { get; set; }
    }

    public async Task SeedAsync(string? password, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < options.MinPasswordLength)
        {
            throw new InvalidOperationException($"Seed:DemoPassword é obrigatória e tem de ter pelo menos {options.MinPasswordLength} caracteres.");
        }

        var tenantA = Guid.CreateVersion7();
        var tenantB = Guid.CreateVersion7();
        var tenantC = Guid.CreateVersion7();
        var hash = passwords.Hash(password);
        var users = new Dictionary<string, User>(StringComparer.Ordinal);

        await using (var scope = scopes.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
            var code = TenantCode.Create(TenantACode).Value;
            if (await db.Tenants.AnyAsync(t => t.Code == code, cancellationToken))
            {
                LogExists(logger);
                await BackfillExamDocumentsAsync(db, cancellationToken);
                await SeedClinicalProfessionalsAsync(db, cancellationToken);
                await RefreshCompanyLogosAsync(db, cancellationToken);
                await BackfillWorkerProfilesAsync(db, cancellationToken);
                return;
            }

            db.Tenants.Add(Licensed(Tenant.Create(tenantA, "Clínica Demo SHST", TenantACode).Value));
            db.Tenants.Add(Licensed(Tenant.Create(tenantB, "Saúde Laboral Demo", TenantBCode).Value));
            // Organização nova: nasce suspensa e fica assim até submeter e ver aprovada a licença.
            db.Tenants.Add(Tenant.Create(tenantC, "Clínica Nova do Lubango", TenantCCode).Value);

            foreach (var (local, name) in DemoUsers)
            {
                var user = User.Create(Guid.CreateVersion7(), $"{local}@{EmailDomain}", name, hash).Value;
                users[local] = user;
                db.Users.Add(user);
            }

            Valid(users["plataforma"].GrantPlatformRole(Roles.PlatformSuperAdmin));
            Valid(users["suporte"].GrantPlatformRole(Roles.PlatformSupport));

            // Tabela de preços de demonstração (adesão 200 000 Kz + 1 500 Kz por colaborador), só se ainda não houver.
            if (!await db.BillingPrices.AnyAsync(cancellationToken))
            {
                db.BillingPrices.Add(Valid(BillingPrice.Create(Guid.CreateVersion7(), 200_000m, 1_500m, clock.GetUtcNow().AddDays(-1), "Tabela de demonstração")));
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        await SeedTenantAAsync(tenantA, users, cancellationToken);
        await SeedTenantBAsync(tenantB, users, cancellationToken);
        await SeedTenantCAsync(tenantC, users, cancellationToken);
        await using (var scope = scopes.CreateAsyncScope())
        {
            await SeedClinicalProfessionalsAsync(scope.ServiceProvider.GetRequiredService<PrevitaDbContext>(), cancellationToken);
        }

        LogCreated(logger, users.Count);
    }

    private async Task SeedTenantAAsync(Guid tenantId, Dictionary<string, User> users, CancellationToken cancellationToken)
    {
        await using var scope = CreateTenantScope(tenantId, users["admin"].Id);
        var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
        var now = clock.GetUtcNow();
        var today = LicenseCalendar.Today(now);

        var kwanza = new CompanySeed(Company(tenantId, "Construções Kwanza, Lda", "5417000101", "Edson Kiala"), 120, 42,
            ["Pedreiro", "Carpinteiro", "Electricista", "Operador de grua", "Encarregado de obra", "Servente", "Soldador", "Engenheiro civil"],
            ["Espirometria"]);
        var petro = new CompanySeed(Company(tenantId, "Petro Serviços do Lobito, SA", "5417000202", "Helena Cardoso"), 450, 60,
            ["Operador de plataforma", "Técnico de manutenção", "Mecânico industrial", "Supervisor HSE", "Engenheiro de processos", "Operador de sala de controlo"],
            ["Espirometria", "Pesquisa de álcool e drogas", "Electrocardiograma (ECG)"]);
        var agro = new CompanySeed(Company(tenantId, "Agro Huambo, Lda", "5417000303", "Feliciano Sambo"), 60, 26,
            ["Tractorista", "Trabalhador agrícola", "Técnico agrónomo", "Operador de armazém", "Aplicador de fitofármacos"],
            ["Teste rápido de malária", "Função hepática (TGO e TGP)"]);
        var logistica = new CompanySeed(Company(tenantId, "Logística Benguela, Lda", "5417000404", "Graciete Lemos"), 35, 22,
            ["Motorista de pesados", "Operador de empilhador", "Fiel de armazém", "Despachante", "Mecânico"],
            ["Pesquisa de álcool e drogas"]);
        // Empresa registada mas ainda sem licença: inactiva (serve para demonstrar o fluxo de licenciamento).
        var hotel = new CompanySeed(Company(tenantId, "Hotel Miramar Luanda, SA", "5417000707", "Yolanda Neto"), 80, 0, [], []);

        var seeds = new[] { kwanza, petro, agro, logistica, hotel };
        AddCompanies(db, CurrentPrice(db), seeds);
        AddOrganizationLicense(db, tenantId, users["plataforma"].Id);
        AddLicenses(db, users["admin"].Id, kwanza.Company, petro.Company, agro.Company, logistica.Company);
        // Histórico: a Construções Kwanza já teve uma licença no ano anterior (substituída pela actual).
        AddPreviousLicense(db, users["admin"].Id, kwanza.Company, today.AddYears(-1).AddDays(-10), today.AddDays(-11));

        db.Memberships.AddRange(
            Member(tenantId, users["admin"], [Roles.TenantAdmin]),
            Member(tenantId, users["gestor"], [Roles.CompanyAdmin], [petro.Company.Id, logistica.Company.Id]),
            Member(tenantId, users["rh"], [Roles.HrManager], [kwanza.Company.Id]),
            Member(tenantId, users["medico"], [Roles.OccupationalDoctor]),
            Member(tenantId, users["enfermeiro"], [Roles.Nurse]),
            Member(tenantId, users["tecnico"], [Roles.OccupationalTechnician]),
            Member(tenantId, users["rececao"], [Roles.Receptionist]),
            Member(tenantId, users["laboratorio"], [Roles.LaboratoryTechnician]),
            Member(tenantId, users["colaborador"], [Roles.Employee], [kwanza.Company.Id]),
            Member(tenantId, users["auditor"], [Roles.Auditor]),
            Member(tenantId, users["multi"], [Roles.TenantAdmin]));

        kwanza.ClientRequester = users["rh"].Id;
        petro.ClientRequester = users["gestor"].Id;
        logistica.ClientRequester = users["gestor"].Id;

        var types = AddExamTypes(db, tenantId, extraActive: "Avaliação para trabalho em altura", extraInactive: "Prova de esforço (já não se faz)");
        var documents = new DocumentNumbers(1);
        foreach (var seed in seeds.Where(s => s.Workers > 0))
        {
            AddWorkersAndExams(db, seed, types, documents, users["medico"].Id, users["laboratorio"].Id, users["rececao"].Id, now);
        }

        AddTenantATickets(db, tenantId, users, kwanza.Company.Id, now);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task SeedTenantBAsync(Guid tenantId, Dictionary<string, User> users, CancellationToken cancellationToken)
    {
        await using var scope = CreateTenantScope(tenantId, users["admin-b"].Id);
        var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
        var now = clock.GetUtcNow();
        var today = LicenseCalendar.Today(now);

        var pescas = new CompanySeed(Company(tenantId, "Pescas do Namibe, Lda", "5417000505", "Domingos Mbala"), 80, 30,
            ["Pescador", "Mestre de embarcação", "Operador de frio", "Manipulador de pescado", "Mecânico naval"],
            ["Teste rápido de malária"]);
        var diamantes = new CompanySeed(Company(tenantId, "Diamantes Lunda Serviços, SA", "5417000606", "Celestino Muteka"), 300, 45,
            ["Operador de draga", "Mineiro", "Geólogo", "Operador de lavaria", "Vigilante", "Mecânico de equipamentos pesados"],
            ["Espirometria", "Raio-X do tórax", "Pesquisa de álcool e drogas"]);

        AddCompanies(db, CurrentPrice(db), pescas, diamantes);
        AddOrganizationLicense(db, tenantId, users["plataforma"].Id);
        AddLicenses(db, users["admin-b"].Id, diamantes.Company);
        // Licença a terminar em 20 dias: aparece nos avisos de renovação.
        AddLicense(db, users["admin-b"].Id, pescas.Company, today.AddDays(-345), today.AddDays(20));

        db.Memberships.AddRange(
            Member(tenantId, users["admin-b"], [Roles.TenantAdmin]),
            Member(tenantId, users["medico-b"], [Roles.OccupationalDoctor]),
            Member(tenantId, users["multi"], [Roles.HrManager]));

        pescas.ClientRequester = users["multi"].Id;

        var types = AddExamTypes(db, tenantId, extraActive: null, extraInactive: null);
        var documents = new DocumentNumbers(500);
        foreach (var seed in new[] { pescas, diamantes })
        {
            AddWorkersAndExams(db, seed, types, documents, users["medico-b"].Id, users["medico-b"].Id, users["admin-b"].Id, now);
        }

        var access = Ticket(tenantId, users["admin-b"].Id, "Pedido de acesso para nova técnica de SHST", TicketCategory.AccessRequest, TicketPriority.Normal, TicketArea.Account, null,
            "Precisamos de criar a conta da nova técnica de segurança que começa na segunda-feira.", now.AddHours(-3));
        var renewal = Ticket(tenantId, users["admin-b"].Id, "Renovação da licença da Pescas do Namibe", TicketCategory.Billing, TicketPriority.High, TicketArea.Billing, pescas.Company.Id,
            "A licença termina daqui a 20 dias. Qual é o procedimento para enviar o comprovativo?", now.AddDays(-1));
        Valid(renewal.Assign(users["suporte"].Id, now.AddHours(-20)));
        Valid(renewal.AddMessage(users["suporte"].Id, TicketAuthorRole.Agent, "Basta ir a Licenças, escolher a empresa e carregar o comprovativo em PDF. A aprovação é feita no próprio dia.", isInternal: false, now.AddHours(-19)));
        db.SupportTickets.AddRange(access, renewal);

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Organização nova, ainda suspensa: o administrador só consegue submeter o comprovativo da licença.</summary>
    private async Task SeedTenantCAsync(Guid tenantId, Dictionary<string, User> users, CancellationToken cancellationToken)
    {
        await using var scope = CreateTenantScope(tenantId, users["admin-c"].Id);
        var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
        db.Memberships.Add(Member(tenantId, users["admin-c"], [Roles.TenantAdmin]));
        await db.SaveChangesAsync(cancellationToken);
    }

    private static void AddTenantATickets(PrevitaDbContext db, Guid tenantId, Dictionary<string, User> users, Guid kwanzaId, DateTimeOffset now)
    {
        // Em curso e atribuído, com nota interna.
        var access = Ticket(tenantId, users["rh"].Id, "Não consigo ver os trabalhadores da Construções Kwanza", TicketCategory.Problem, TicketPriority.High, TicketArea.Workers, kwanzaId,
            "Desde ontem a lista aparece vazia para a minha conta.", now.AddDays(-2));
        Valid(access.Assign(users["admin"].Id, now.AddDays(-2).AddHours(1)));
        Valid(access.AddMessage(users["admin"].Id, TicketAuthorRole.Agent, "Nota interna: o âmbito da conta só tem a Kwanza, está correcto. Verificar filtros.", isInternal: true, now.AddDays(-1)));

        // À espera do requerente (o agente respondeu).
        var phone = Ticket(tenantId, users["colaborador"].Id, "Como actualizo o meu número de telefone?", TicketCategory.Question, TicketPriority.Low, TicketArea.Account, null,
            "Mudei de número e quero receber as notificações no novo.", now.AddHours(-30));
        Valid(phone.AddMessage(users["admin"].Id, TicketAuthorRole.Agent, "Pode alterar em «A minha conta». Se não aparecer o campo, diga-nos o número novo e tratamos nós.", isInternal: false, now.AddHours(-26)));

        // Aberto, sugestão.
        var filter = Ticket(tenantId, users["medico"].Id, "Sugestão: filtro por tipo de exame", TicketCategory.FeatureRequest, TicketPriority.Normal, TicketArea.Scheduling, null,
            "Seria útil filtrar as marcações por exame periódico, admissão ou regresso ao trabalho.", now.AddHours(-1));

        // Urgente, área clínica (só agentes com acesso à área clínica o vêem, além do requerente).
        var clinical = Ticket(tenantId, users["enfermeiro"].Id, "Resultados de audiometria não ficam gravados", TicketCategory.Incident, TicketPriority.Urgent, TicketArea.Clinical, null,
            "Ao gravar o resultado da audiometria aparece erro e o exame fica pendente.", now.AddMinutes(-40));

        // Resolvido.
        var report = Ticket(tenantId, users["tecnico"].Id, "Relatório de aptidões em falta", TicketCategory.Question, TicketPriority.Normal, TicketArea.Clinical, null,
            "Onde vejo as aptidões dos trabalhadores da Petro Serviços?", now.AddDays(-6));
        Valid(report.AddMessage(users["admin"].Id, TicketAuthorRole.Agent, "Em Exames, filtre por empresa e estado «Concluído»: cada exame mostra a aptidão e a validade.", isInternal: false, now.AddDays(-5)));
        Valid(report.ChangeStatus(TicketStatus.Resolved, TicketAuthorRole.Agent, now.AddDays(-5)));

        // Fechado.
        var login = Ticket(tenantId, users["rececao"].Id, "Esqueci-me da palavra-passe", TicketCategory.AccessRequest, TicketPriority.Normal, TicketArea.Account, null,
            "Não consigo entrar desde sexta-feira.", now.AddDays(-12));
        Valid(login.AddMessage(users["admin"].Id, TicketAuthorRole.Agent, "Use «Esqueceu-se da palavra-passe?» no ecrã de entrada: recebe um código por email.", isInternal: false, now.AddDays(-12).AddHours(2)));
        Valid(login.AddMessage(users["rececao"].Id, TicketAuthorRole.Requester, "Já consegui, obrigada!", isInternal: false, now.AddDays(-11)));
        Valid(login.ChangeStatus(TicketStatus.Closed, TicketAuthorRole.Requester, now.AddDays(-11)));

        db.SupportTickets.AddRange(access, phone, filter, clinical, report, login);
    }

    /// <summary>
    /// Trabalhadores com nomes, documentos e funções plausíveis, e um histórico de exames que cobre todos os casos.
    /// A posição de cada trabalhador decide o caso (i % 10), por isso as proporções são estáveis.
    /// <para>
    /// Regra do negócio: a empresa cliente pede (sem data) e a prestadora marca. Os pedidos pendentes vêm do RH ou
    /// do administrador da empresa; das marcações, umas resultam de um pedido do cliente e outras foram feitas pela
    /// clínica sem pedido (o RH vê-as na mesma).
    /// </para>
    /// </summary>
    private static void AddWorkersAndExams(
        PrevitaDbContext db,
        CompanySeed seed,
        Dictionary<string, ExamType> types,
        DocumentNumbers documents,
        Guid doctor,
        Guid lab,
        Guid requester,
        DateTimeOffset now)
    {
        var company = seed.Company;
        var baseExams = new[] { "Exame clínico geral", "Acuidade visual", "Audiometria tonal", "Hemograma completo", "Glicemia em jejum" };
        var periodic = baseExams.Concat(seed.ExtraExams).Select(name => types[name]).DistinctBy(t => t.Id).ToArray();
        var admission = periodic.Append(types["Raio-X do tórax"]).DistinctBy(t => t.Id).ToArray();
        var salt = (company.TaxNumber.Value[^3] - '0') * 7;
        var completedCount = 0;
        var client = seed.ClientRequester ?? requester;

        for (var i = 0; i < seed.Workers; i++)
        {
            var female = (i + salt) % 3 == 0;
            var first = female ? FemaleNames[((i * 7) + salt) % FemaleNames.Length] : MaleNames[((i * 7) + salt) % MaleNames.Length];
            var name = $"{first} {Surnames[((i * 11) + salt) % Surnames.Length]} {Surnames[((i * 5) + salt + 3) % Surnames.Length]}";
            var worker = Valid(Worker.Create(
                Guid.CreateVersion7(),
                company.TenantId,
                company.Id,
                DemoProfile(name, documents.Next(), seed.JobTitles[i % seed.JobTitles.Length], female, company, i + salt, i + 1, DateOnly.FromDateTime(now.UtcDateTime)),
                DateOnly.FromDateTime(now.UtcDateTime)));
            db.Workers.Add(worker);
            Valid(company.AdmitWorker());

            var hour = 8 + (i % 7);
            switch (i % 10)
            {
                case 0:
                    // Exame periódico vencido (feito há mais de um ano).
                    Complete(db, worker, company.Name, ExamKind.Periodic, periodic, now.AddDays(-(372 + (i % 40))).At(hour), doctor, lab, requester, completedCount++);
                    break;
                case 1:
                    // Válido, mas a vencer nos próximos 30 dias.
                    Complete(db, worker, company.Name, ExamKind.Periodic, periodic, now.AddDays(-(338 + (i % 25))).At(hour), doctor, lab, requester, completedCount++);
                    break;
                case 2 or 3 or 4 or 5:
                    Complete(db, worker, company.Name, ExamKind.Periodic, periodic, now.AddDays(-(15 + (i * 13 % 280))).At(hour), doctor, lab, requester, completedCount++);
                    break;
                case 6:
                    // Admitido há pouco: exame de admissão concluído.
                    Complete(db, worker, company.Name, ExamKind.Admission, admission, now.AddDays(-(3 + (i % 20))).At(hour), doctor, lab, requester, completedCount++);
                    break;
                case 7:
                    // Exame antigo vencido e o periódico novo já marcado (próximas duas semanas).
                    Complete(db, worker, company.Name, ExamKind.Periodic, periodic, now.AddDays(-(400 + (i % 30))).At(hour), doctor, lab, requester, completedCount++);
                    var when = now.AddDays(1 + (i % 14)).At(hour);
                    OccupationalExam scheduled;
                    if (i % 3 == 0)
                    {
                        // Pedido pela empresa cliente e depois marcado pela clínica.
                        scheduled = Valid(OccupationalExam.Request(Guid.CreateVersion7(), company.TenantId, company.Id, worker.Id, ExamKind.Periodic, client, null, periodic, now.AddDays(-4)));
                        Valid(scheduled.Schedule(when, now.AddDays(-2)));
                    }
                    else
                    {
                        // Marcado directamente pela clínica, sem pedido do cliente.
                        scheduled = Valid(OccupationalExam.Request(Guid.CreateVersion7(), company.TenantId, company.Id, worker.Id, ExamKind.Periodic, requester, when, periodic, now.AddDays(-2)));
                    }

                    if (i % 20 == 7)
                    {
                        // Já começou: alguns resultados gravados, outros pendentes.
                        // Marcado para hoje (há até três horas): de manhã cedo não pode cair no dia anterior, que já é histórico.
                        var started = new DateTimeOffset(Math.Max(now.AddHours(-3).UtcTicks, now.UtcDateTime.Date.Ticks), TimeSpan.Zero);
                        Valid(scheduled.Schedule(started, started));
                        foreach (var item in scheduled.Items.Take(2))
                        {
                            Valid(scheduled.RecordResult(item.Id, ExamItemOutcome.Normal, null, started, lab, now));
                        }
                    }

                    db.OccupationalExams.Add(scheduled);
                    break;
                case 8:
                    // Pedido da empresa cliente, sem data: a clínica ainda tem de marcar.
                    var returning = i % 20 == 8;
                    db.OccupationalExams.Add(Valid(OccupationalExam.Request(Guid.CreateVersion7(), company.TenantId, company.Id, worker.Id,
                        returning ? ExamKind.ReturnToWork : ExamKind.Admission, client, null, returning ? periodic : admission, now.AddDays(-(1 + (i % 5))))));
                    break;
                default:
                    if (i % 20 == 9)
                    {
                        var cancelled = Valid(OccupationalExam.Request(Guid.CreateVersion7(), company.TenantId, company.Id, worker.Id, ExamKind.Occasional, requester,
                            now.AddDays(-8).At(hour), periodic, now.AddDays(-15)));
                        Valid(cancelled.Cancel("O trabalhador estava de férias; remarcar no regresso.", now.AddDays(-9)));
                        db.OccupationalExams.Add(cancelled);
                    }

                    break;
            }

            // Alguns trabalhadores saíram da empresa (inactivos): libertam a vaga.
            if (i % 17 == 16)
            {
                Valid(worker.Deactivate());
                company.ReleaseWorker();
            }
        }
    }

    /// <summary>Exame concluído na data indicada, com resultados de todos os itens e uma aptidão variada.</summary>
    private static void Complete(PrevitaDbContext db, Worker worker, string companyName, ExamKind kind, IReadOnlyCollection<ExamType> types, DateTimeOffset at, Guid doctor, Guid lab, Guid requester, int n)
    {
        var exam = Valid(OccupationalExam.Request(Guid.CreateVersion7(), worker.TenantId, worker.CompanyId, worker.Id, kind, requester, at, types, at.AddDays(-7)));
        var altered = n % 4 == 1;
        var index = 0;
        foreach (var item in exam.Items)
        {
            var isAltered = altered && index == 2;
            Valid(exam.RecordResult(item.Id, isAltered ? ExamItemOutcome.Altered : ExamItemOutcome.Normal,
                isAltered ? AlteredResults[n % AlteredResults.Length] : null, at.AddMinutes(10 * index), lab, at.AddMinutes(10 * index)));
            index++;
        }

        var aptitude = n % 29 == 13 ? Aptitude.Unfit : n % 13 == 5 ? Aptitude.TemporarilyUnfit : n % 6 == 3 ? Aptitude.FitWithRestrictions : Aptitude.Fit;
        var restrictions = aptitude == Aptitude.FitWithRestrictions ? Restrictions[n % Restrictions.Length] : null;
        var notes = aptitude switch
        {
            Aptitude.Unfit => "Inapto para a função actual. Proposta de reafectação a funções administrativas.",
            Aptitude.TemporarilyUnfit => "Inapto temporariamente; reavaliar após tratamento (cerca de 30 dias).",
            _ => altered ? "Alteração ligeira sem impacto na função; vigiar no próximo periódico." : "Sem alterações relevantes.",
        };
        var recommendations = altered ? "Repetir o exame alterado no próximo periódico." : null;
        DateOnly? validUntil = aptitude is Aptitude.Fit or Aptitude.FitWithRestrictions ? DateOnly.FromDateTime(at.UtcDateTime).AddYears(1) : null;
        Valid(exam.Complete(aptitude, notes, restrictions, recommendations, validUntil, doctor, at.AddHours(2)));
        db.OccupationalExams.Add(exam);

        // Três em cada quatro exames concluídos já têm o comprovativo carregado pelo médico (o resto fica para a demo).
        if (n % 4 != 3)
        {
            db.ExamDocuments.Add(Proof(exam, worker.FullName, worker.DocumentNumber, worker.JobTitle, companyName, doctor));
        }
    }

    /// <summary>Ficha de aptidão em PDF, carregada pelo médico que concluiu o exame, 1 hora depois.</summary>
    private static ExamDocument Proof(OccupationalExam exam, string workerName, string? documentNumber, string? jobTitle, string companyName, Guid doctor)
    {
        var examKind = exam.Kind switch
        {
            ExamKind.Admission => "Admissão",
            ExamKind.Periodic => "Periódico",
            ExamKind.ReturnToWork => "Regresso ao trabalho",
            ExamKind.JobChange => "Mudança de função",
            ExamKind.Dismissal => "Saída",
            _ => "Ocasional",
        };
        var completedAt = exam.CompletedAt ?? exam.CreatedAt;
        var pdf = DemoPdf.AptitudeCertificate(
            exam.Id,
            workerName,
            documentNumber,
            jobTitle,
            companyName,
            examKind,
            exam.Aptitude!.Value,
            exam.Restrictions,
            exam.Recommendations,
            completedAt.UtcDateTime,
            exam.ValidUntil);
        return Valid(ExamDocument.Create(exam, $"Ficha de aptidão - {workerName}.pdf", pdf, doctor, completedAt.AddHours(1)));
    }

    /// <summary>
    /// Bases criadas antes dos comprovativos: carrega-os (três em cada quatro exames concluídos, pela ordem de
    /// conclusão) nas organizações de demonstração que ainda não têm nenhum. Idempotente.
    /// </summary>
    private async Task BackfillExamDocumentsAsync(PrevitaDbContext root, CancellationToken cancellationToken)
    {
        var added = 0;
        foreach (var (code, adminLocal) in new[] { (TenantACode, "admin"), (TenantBCode, "admin-b") })
        {
            var tenantCode = TenantCode.Create(code).Value;
            var tenantId = await root.Tenants.Where(t => t.Code == tenantCode).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(cancellationToken);
            var email = EmailAddress.Create($"{adminLocal}@{EmailDomain}").Value;
            var adminId = await root.Users.Where(u => u.Email == email).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(cancellationToken);
            if (tenantId is null || adminId is null)
            {
                continue;
            }

            await using var scope = CreateTenantScope(tenantId.Value, adminId.Value);
            var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
            if (await db.ExamDocuments.AnyAsync(cancellationToken))
            {
                continue;
            }

            var exams = await db.OccupationalExams
                .Where(e => e.Status == ExamStatus.Completed && e.ExaminedBy != null)
                .OrderBy(e => e.CompletedAt)
                .ToListAsync(cancellationToken);
            var workerIds = exams.Select(e => e.WorkerId).Distinct().ToList();
            var workers = await db.Workers.AsNoTracking().Where(w => workerIds.Contains(w.Id)).ToDictionaryAsync(w => w.Id, cancellationToken);
            var companyIds = exams.Select(e => e.CompanyId).Distinct().ToList();
            var companies = await db.Companies.AsNoTracking().Where(c => companyIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
            for (var i = 0; i < exams.Count; i++)
            {
                if (i % 4 == 3
                    || !workers.TryGetValue(exams[i].WorkerId, out var worker)
                    || !companies.TryGetValue(exams[i].CompanyId, out var companyName))
                {
                    continue;
                }

                db.ExamDocuments.Add(Proof(exams[i], worker.FullName, worker.DocumentNumber, worker.JobTitle, companyName, exams[i].ExaminedBy!.Value));
                added++;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        if (added > 0)
        {
            LogBackfilled(logger, added);
        }
    }

    /// <summary>
    /// Bases criadas com os logótipos antigos (iniciais): troca-os pelos de cada sector, só nas empresas de
    /// demonstração e só quando a imagem é diferente. Idempotente.
    /// </summary>
    private async Task RefreshCompanyLogosAsync(PrevitaDbContext root, CancellationToken cancellationToken)
    {
        var updated = 0;
        foreach (var (code, adminLocal) in new[] { (TenantACode, "admin"), (TenantBCode, "admin-b") })
        {
            var tenantCode = TenantCode.Create(code).Value;
            var tenantId = await root.Tenants.Where(t => t.Code == tenantCode).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(cancellationToken);
            var email = EmailAddress.Create($"{adminLocal}@{EmailDomain}").Value;
            var adminId = await root.Users.Where(u => u.Email == email).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(cancellationToken);
            if (tenantId is null || adminId is null)
            {
                continue;
            }

            await using var scope = CreateTenantScope(tenantId.Value, adminId.Value);
            var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
            foreach (var company in await db.Companies.ToListAsync(cancellationToken))
            {
                if (Logo(company.TaxNumber.Value) is not { } image)
                {
                    continue;
                }

                var current = await db.CompanyLogos.FirstOrDefaultAsync(l => l.CompanyId == company.Id, cancellationToken);
                if (current is null)
                {
                    db.CompanyLogos.Add(Valid(CompanyLogo.Create(company, image)));
                    updated++;
                }
                else if (!current.Content.AsSpan().SequenceEqual(image))
                {
                    Valid(current.Replace(image));
                    updated++;
                }
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        if (updated > 0)
        {
            LogLogosRefreshed(logger, updated);
        }
    }

    /// <summary>
    /// Dados pessoais de demonstração, determinísticos: idade entre 20 e 59 anos, morada, telefone (sempre), email
    /// (dois em cada três) e número de colaborador com o prefixo da empresa.
    /// </summary>
    private static WorkerProfile DemoProfile(string name, string document, string? jobTitle, bool female, Company company, int n, int sequence, DateOnly today)
    {
        var birthDate = today.AddYears(-(20 + (n * 7 % 40))).AddDays(-(n * 37 % 360));
        var phone = string.Create(CultureInfo.InvariantCulture, $"+244 9{2 + (n % 3)}{n % 10} {(n * 131) % 1000:000} {(n * 977) % 1000:000}");
        var parts = name.Split(' ');
        var email = n % 3 == 2
            ? null
            : $"{Ascii(parts[0])}.{Ascii(parts[^1])}{n % 100}@{Ascii(company.Name.Split(' ', ',')[0])}.co.ao";
        var prefix = new string(company.Name.Where(char.IsUpper).Take(2).ToArray());
        return new WorkerProfile(
            name,
            document,
            jobTitle,
            female ? Gender.Female : Gender.Male,
            birthDate,
            Addresses[n % Addresses.Length],
            phone,
            email,
            string.Create(CultureInfo.InvariantCulture, $"{prefix}-{sequence:0000}"));
    }

    /// <summary>
    /// Só letras e algarismos ASCII, em minúsculas, com os acentos do português tirados à mão: com
    /// InvariantGlobalization o <c>Normalize(FormD)</c> não decompõe "ã" em "a" + til.
    /// </summary>
    private static string Ascii(string value)
    {
        const string accented = "áàâãäçéèêëíìîïñóòôõöúùûü";
        const string plain = "aaaaaceeeeiiiinooooouuuu";
        return new string(value.ToLowerInvariant()
            .Select(c => accented.IndexOf(c, StringComparison.Ordinal) is var i and >= 0 ? plain[i] : c)
            .Where(char.IsAsciiLetterOrDigit)
            .ToArray());
    }

    /// <summary>
    /// Email de demonstração gerado antes da correcção do <see cref="Ascii"/> ("sebastio" em vez de "sebastiao"):
    /// refaz-se a partir do nome e da empresa, mantendo o número. Null se já está certo ou não é de demonstração.
    /// </summary>
    private static string? RepairedDemoEmail(Worker worker, Company company)
    {
        if (worker.Email is not { } email || !email.EndsWith(".co.ao", StringComparison.Ordinal))
        {
            return null;
        }

        var local = email[..email.IndexOf('@', StringComparison.Ordinal)];
        var digits = new string(local.Reverse().TakeWhile(char.IsAsciiDigit).Reverse().ToArray());
        var parts = worker.FullName.Split(' ');
        var expected = $"{Ascii(parts[0])}.{Ascii(parts[^1])}{digits}@{Ascii(company.Name.Split(' ', ',')[0])}.co.ao";
        return expected == email ? null : expected;
    }

    /// <summary>
    /// Bases criadas antes dos dados pessoais: completa os trabalhadores de demonstração sem género, data de
    /// nascimento ou morada. O género vem do primeiro nome. Idempotente.
    /// </summary>
    private async Task BackfillWorkerProfilesAsync(PrevitaDbContext root, CancellationToken cancellationToken)
    {
        var updated = 0;
        foreach (var (code, adminLocal) in new[] { (TenantACode, "admin"), (TenantBCode, "admin-b") })
        {
            var tenantCode = TenantCode.Create(code).Value;
            var tenantId = await root.Tenants.Where(t => t.Code == tenantCode).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(cancellationToken);
            var email = EmailAddress.Create($"{adminLocal}@{EmailDomain}").Value;
            var adminId = await root.Users.Where(u => u.Email == email).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(cancellationToken);
            if (tenantId is null || adminId is null)
            {
                continue;
            }

            await using var scope = CreateTenantScope(tenantId.Value, adminId.Value);
            var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
            var pending = await db.Workers.Where(w => w.Gender == null || w.BirthDate == null || w.Address == null).OrderBy(w => w.CreatedAt).ToListAsync(cancellationToken);
            var withEmail = await db.Workers.Where(w => w.Email != null && w.Gender != null && w.BirthDate != null && w.Address != null).ToListAsync(cancellationToken);
            var companies = await db.Companies.ToDictionaryAsync(c => c.Id, cancellationToken);
            var sequences = new Dictionary<Guid, int>();
            var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);

            foreach (var worker in withEmail)
            {
                if (RepairedDemoEmail(worker, companies[worker.CompanyId]) is { } repaired)
                {
                    var profile = new WorkerProfile(worker.FullName, worker.DocumentNumber, worker.JobTitle, worker.Gender, worker.BirthDate, worker.Address, worker.Phone, repaired, worker.EmployeeNumber);
                    Valid(worker.Update(profile, today));
                    updated++;
                }
            }

            foreach (var worker in pending)
            {
                var sequence = sequences[worker.CompanyId] = sequences.GetValueOrDefault(worker.CompanyId) + 1;
                var female = FemaleNames.Contains(worker.FullName.Split(' ')[0], StringComparer.Ordinal);
                var document = worker.DocumentNumber ?? string.Create(CultureInfo.InvariantCulture, $"BI{worker.Id.ToString("N")[..12].ToUpperInvariant()}");
                var n = (int)(worker.Id.ToByteArray()[^1] % 97) + sequence;
                Valid(worker.Update(DemoProfile(worker.FullName, document, worker.JobTitle, female, companies[worker.CompanyId], n, sequence, today), today));
                updated++;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        if (updated > 0)
        {
            LogWorkersCompleted(logger, updated);
        }
    }

    /// <summary>Cédulas do corpo clínico de demonstração (Ordem dos Médicos / dos Enfermeiros de Angola).</summary>
    private static readonly (string TenantCode, string Admin, string Local, string License, string Specialty, string Phone)[] Professionals =
    [
        (TenantACode, "admin", "medico", "OMA-2041", "Medicina do Trabalho", "+244 923 000 101"),
        (TenantACode, "admin", "enfermeiro", "OEA-7310", "Enfermagem do Trabalho", "+244 923 000 102"),
        (TenantACode, "admin", "laboratorio", "TDT-0458", "Análises Clínicas", "+244 923 000 103"),
        (TenantBCode, "admin-b", "medico-b", "OMA-3187", "Medicina do Trabalho", "+244 924 000 201"),
    ];

    /// <summary>Regista a cédula de cada profissional de demonstração que ainda não a tem. Idempotente.</summary>
    private async Task SeedClinicalProfessionalsAsync(PrevitaDbContext root, CancellationToken cancellationToken)
    {
        foreach (var group in Professionals.GroupBy(p => (p.TenantCode, p.Admin)))
        {
            var tenantCode = TenantCode.Create(group.Key.TenantCode).Value;
            var tenantId = await root.Tenants.Where(t => t.Code == tenantCode).Select(t => (Guid?)t.Id).FirstOrDefaultAsync(cancellationToken);
            var adminEmail = EmailAddress.Create($"{group.Key.Admin}@{EmailDomain}").Value;
            var adminId = await root.Users.Where(u => u.Email == adminEmail).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(cancellationToken);
            if (tenantId is null || adminId is null)
            {
                continue;
            }

            await using var scope = CreateTenantScope(tenantId.Value, adminId.Value);
            var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
            foreach (var professional in group)
            {
                var email = EmailAddress.Create($"{professional.Local}@{EmailDomain}").Value;
                var userId = await root.Users.Where(u => u.Email == email).Select(u => (Guid?)u.Id).FirstOrDefaultAsync(cancellationToken);
                if (userId is null || await db.ClinicalProfessionals.AnyAsync(p => p.UserId == userId, cancellationToken))
                {
                    continue;
                }

                db.ClinicalProfessionals.Add(Valid(ClinicalProfessional.Create(tenantId.Value, userId.Value, professional.License, professional.Specialty, professional.Phone, clock.GetUtcNow())));
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private static Dictionary<string, ExamType> AddExamTypes(PrevitaDbContext db, Guid tenantId, string? extraActive, string? extraInactive)
    {
        var types = ExamType.Defaults.ToDictionary(d => d.Name, d => Valid(ExamType.Create(Guid.CreateVersion7(), tenantId, d.Name, d.Category)), StringComparer.Ordinal);
        if (extraActive is not null)
        {
            types[extraActive] = Valid(ExamType.Create(Guid.CreateVersion7(), tenantId, extraActive, ExamTypeCategory.Clinical));
        }

        db.ExamTypes.AddRange(types.Values);
        if (extraInactive is not null)
        {
            var inactive = Valid(ExamType.Create(Guid.CreateVersion7(), tenantId, extraInactive, ExamTypeCategory.Functional));
            Valid(inactive.Deactivate());
            db.ExamTypes.Add(inactive);
        }

        return types;
    }

    private AsyncServiceScope CreateTenantScope(Guid tenantId, Guid actorUserId)
    {
        var scope = scopes.CreateAsyncScope();
        if (scope.ServiceProvider.GetRequiredService<ITenantContext>() is not RequestContext context)
        {
            throw new InvalidOperationException("O seed precisa do RequestContext como ITenantContext.");
        }

        context.Initialize(actorUserId, Guid.CreateVersion7(), tenantId, null, new HashSet<string>(), []);
        return scope;
    }

    private BillingPrice? CurrentPrice(PrevitaDbContext db) =>
        db.BillingPrices.Where(p => p.EffectiveFrom <= clock.GetUtcNow()).OrderByDescending(p => p.EffectiveFrom).FirstOrDefault();

    /// <summary>Empresas com logótipo e adesão anual (limite de colaboradores contratado).</summary>
    private void AddCompanies(PrevitaDbContext db, BillingPrice? price, params CompanySeed[] seeds)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        foreach (var seed in seeds)
        {
            db.Companies.Add(seed.Company);
            if (Logo(seed.Company.TaxNumber.Value) is { } logo)
            {
                db.CompanyLogos.Add(Valid(CompanyLogo.Create(seed.Company, logo)));
            }

            if (price is not null)
            {
                db.Subscriptions.Add(Valid(Subscription.Start(Guid.CreateVersion7(), seed.Company.TenantId, seed.Company.Id, price, seed.EmployeeLimit, today)));
            }
        }
    }

    private static byte[]? Logo(string taxNumber)
    {
        using var stream = typeof(DemoDataSeeder).Assembly.GetManifestResourceStream($"Previta.Infrastructure.Seeding.Logos.{taxNumber}.png");
        if (stream is null)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>Organização de demonstração já activa (uma nova nasce suspensa até ter licença).</summary>
    private static Tenant Licensed(Tenant tenant)
    {
        Valid(tenant.Reactivate());
        return tenant;
    }

    /// <summary>
    /// Licença anual da organização (sem comprovativo): sem ela o previta-worker suspendia a organização.
    /// Inserida dentro do âmbito do tenant, porque a tabela de licenças está protegida por RLS.
    /// </summary>
    private void AddOrganizationLicense(PrevitaDbContext db, Guid tenantId, Guid reviewer)
    {
        var now = clock.GetUtcNow();
        var today = LicenseCalendar.Today(now);
        db.Licenses.Add(License.ForOperatorOrganization(Guid.CreateVersion7(), tenantId, today, today.AddYears(1), reviewer, now, LicenseReason));
    }

    /// <summary>Licença anual sem comprovativo (excepção de demonstração) e empresa activa.</summary>
    private void AddLicenses(PrevitaDbContext db, Guid reviewer, params Company[] companies)
    {
        var today = LicenseCalendar.Today(clock.GetUtcNow());
        foreach (var company in companies)
        {
            AddLicense(db, reviewer, company, today, today.AddYears(1));
        }
    }

    private void AddLicense(PrevitaDbContext db, Guid reviewer, Company company, DateOnly from, DateOnly until)
    {
        db.Licenses.Add(Valid(License.ActivateWithoutProof(Guid.CreateVersion7(), company.TenantId, company.Id, LicenseTarget.Company, from, until, LicenseReason, reviewer, clock.GetUtcNow())));
        if (company.Status == CompanyStatus.Inactive)
        {
            Valid(company.Activate());
        }
    }

    private void AddPreviousLicense(PrevitaDbContext db, Guid reviewer, Company company, DateOnly from, DateOnly until)
    {
        var previous = Valid(License.ActivateWithoutProof(Guid.CreateVersion7(), company.TenantId, company.Id, LicenseTarget.Company, from, until,
            "Licença do ano anterior (Seed:DemoData).", reviewer, clock.GetUtcNow().AddYears(-1)));
        previous.Supersede();
        db.Licenses.Add(previous);
    }

    private static Company Company(Guid tenantId, string name, string taxNumber, string contactName)
    {
        var domain = taxNumber[^4..];
        return Valid(Previta.Domain.Organization.Companies.Company.Register(
            Guid.CreateVersion7(),
            tenantId,
            new CompanyRegistration(name, taxNumber, $"rh{domain}@{EmailDomain}", "+244 923 000 " + domain[1..], "Luanda, Angola", contactName)));
    }

    private static Membership Member(Guid tenantId, User user, string[] roles, Guid[]? scope = null) =>
        Valid(Membership.Create(Guid.CreateVersion7(), tenantId, user.Id, roles, scope ?? []));

    private static SupportTicket Ticket(Guid tenantId, Guid requester, string subject, TicketCategory category, TicketPriority priority, TicketArea area, Guid? resourceId, string body, DateTimeOffset at) =>
        Valid(SupportTicket.Open(Guid.CreateVersion7(), tenantId, requester, subject, category, priority, area, resourceId, body, at));

    private static void Valid(Result result)
    {
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Dados de demonstração inválidos: {result.Error.Code}");
        }
    }

    private static T Valid<T>(Result<T> result) =>
        result.IsSuccess ? result.Value : throw new InvalidOperationException($"Dados de demonstração inválidos: {result.Error.Code}");

    [LoggerMessage(Level = LogLevel.Information, Message = "Comprovativos de exame de demonstração carregados: {Count}")]
    private static partial void LogBackfilled(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Trabalhadores de demonstração com dados pessoais completados ou corrigidos: {Count}")]
    private static partial void LogWorkersCompleted(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Logótipos das empresas de demonstração actualizados: {Count}")]
    private static partial void LogLogosRefreshed(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Dados de demonstração já existem; nada a fazer")]
    private static partial void LogExists(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Dados de demonstração criados: 3 organizações e {Users} utilizadores")]
    private static partial void LogCreated(ILogger logger, int users);

    /// <summary>Números de BI angolanos fictícios e únicos por organização (ex.: 004512378LA042).</summary>
    private sealed class DocumentNumbers(int start)
    {
        private static readonly string[] Provinces = ["LA", "BA", "HO", "HA", "NE", "UE", "ME", "LN"];
        private int _next = start;

        public string Next()
        {
            var n = _next++;
            return $"{4_500_000 + (n * 7_919 % 4_000_000):D9}{Provinces[n % Provinces.Length]}{(n * 37 % 999) + 1:D3}";
        }
    }
}

internal static class DemoDates
{
    /// <summary>Mesmo dia, à hora indicada (hora de Luanda, UTC+1), para as marcações parecerem reais.</summary>
    public static DateTimeOffset At(this DateTimeOffset value, int hour)
    {
        var luanda = value.ToOffset(TimeSpan.FromHours(1));
        return new DateTimeOffset(luanda.Year, luanda.Month, luanda.Day, hour, 0, 0, TimeSpan.FromHours(1)).ToUniversalTime();
    }
}
