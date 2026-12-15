using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Application.Security;
using Previta.Domain.Clinical.ExamTypes;
using Previta.Infrastructure.Persistence;

namespace Previta.Infrastructure.Seeding;

/// <summary>
/// Dados base de cada organização: o catálogo clínico (<see cref="ExamType.Defaults"/>). As tabelas clínicas têm
/// RLS por tenant, por isso cada organização é tratada num scope próprio com o tenant dela na ligação, como um
/// pedido feito dentro da organização. Só carrega num catálogo vazio: nunca mexe num catálogo já criado.
/// </summary>
public sealed partial class TenantDefaults(IServiceScopeFactory scopes, ILogger<TenantDefaults> logger) : ITenantDefaults
{
    public async Task<int> EnsureAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        try
        {
            return await LoadClinicalCatalogAsync(tenantId, cancellationToken);
        }
#pragma warning disable CA1031 // A organização já está gravada: uma falha aqui não pode desfazer o pedido.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            LogFailed(logger, ex, tenantId);
            return 0;
        }
    }

    /// <summary>
    /// Seeder de produção (migrator): carrega o catálogo clínico base nas organizações que ainda não têm nenhum
    /// exame no catálogo. Idempotente. Devolve quantas organizações receberam o catálogo.
    /// </summary>
    public async Task<int> EnsureAllAsync(CancellationToken cancellationToken)
    {
        List<Guid> tenantIds;
        await using (var scope = scopes.CreateAsyncScope())
        {
            // platform.tenants não tem RLS: o migrator vê todas as organizações.
            var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
            tenantIds = await db.Tenants.AsNoTracking().Select(t => t.Id).ToListAsync(cancellationToken);
        }

        var loaded = 0;
        foreach (var tenantId in tenantIds)
        {
            if (await LoadClinicalCatalogAsync(tenantId, cancellationToken) > 0)
            {
                loaded++;
            }
        }

        LogBackfilled(logger, loaded, tenantIds.Count);
        return loaded;
    }

    private async Task<int> LoadClinicalCatalogAsync(Guid tenantId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        if (scope.ServiceProvider.GetRequiredService<ITenantContext>() is not RequestContext context)
        {
            throw new InvalidOperationException("Os dados base precisam do RequestContext como ITenantContext.");
        }

        // Sem utilizador nem permissões: só o tenant, para o filtro global e a RLS.
        context.Initialize(Guid.Empty, Guid.Empty, tenantId, null, new HashSet<string>(), []);
        var db = scope.ServiceProvider.GetRequiredService<PrevitaDbContext>();
        if (await db.ExamTypes.AnyAsync(cancellationToken))
        {
            return 0;
        }

        foreach (var (name, category) in ExamType.Defaults)
        {
            db.ExamTypes.Add(ExamType.Create(Guid.CreateVersion7(), tenantId, name, category).Value);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Outro processo carregou o catálogo ao mesmo tempo (nome único por organização): fica o dele.
            return 0;
        }

        return ExamType.Defaults.Count;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Não foi possível carregar o catálogo clínico base da organização {TenantId}")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid tenantId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Catálogo clínico base carregado em {Loaded} de {Total} organizações")]
    private static partial void LogBackfilled(ILogger logger, int loaded, int total);
}
