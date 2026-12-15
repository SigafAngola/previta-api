namespace Previta.Application.Platform.Tenants.Ports;

/// <summary>
/// Dados base de uma organização: o catálogo clínico (exames complementares base). Corre no contexto da própria
/// organização (RLS), depois de ela estar gravada. Não cria dados de negócio (empresas, trabalhadores, preços):
/// esses são criados na aplicação.
/// </summary>
public interface ITenantDefaults
{
    /// <summary>
    /// Carrega o catálogo clínico base se a organização ainda não tiver nenhum exame no catálogo (não mexe num
    /// catálogo já criado). Devolve quantos exames acrescentou. Uma falha fica registada no log e devolve 0: a
    /// organização já existe e o administrador pode carregar o catálogo base no ecrã do catálogo.
    /// </summary>
    Task<int> EnsureAsync(Guid tenantId, CancellationToken cancellationToken);
}
