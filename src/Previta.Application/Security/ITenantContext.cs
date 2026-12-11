namespace Previta.Application.Security;

/// <summary>
/// Quem está a pedir e em que tenant. Construído a partir do token autenticado e de uma membership activa
/// verificada na base de dados; nunca a partir do payload.
/// </summary>
public interface ITenantContext
{
    bool IsAuthenticated { get; }

    Guid? UserId { get; }

    Guid? SessionId { get; }

    /// <summary>Tenant activo. Nulo fora de um tenant (ex.: endpoints de plataforma ou de sessão).</summary>
    Guid? TenantId { get; }

    Guid? MembershipId { get; }

    /// <summary>Papel de plataforma do utilizador, se for da equipa PREVITA.</summary>
    string? PlatformRole { get; }

    /// <summary>Permissões efectivas: as da membership activa mais as do papel de plataforma.</summary>
    IReadOnlySet<string> Permissions { get; }

    /// <summary>Empresas a que a membership está limitada. Vazio = todas as do tenant.</summary>
    IReadOnlyList<Guid> CompanyScope { get; }
}
