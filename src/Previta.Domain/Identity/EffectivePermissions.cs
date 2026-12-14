namespace Previta.Domain.Identity;

/// <summary>
/// Serviço de domínio: permissões efectivas de um utilizador num pedido, ou seja as da membership activa mais
/// as do papel de plataforma (equipa PREVITA), se o tiver. Sem tenant nem papel de plataforma não há permissões
/// (só as operações sobre a própria conta).
/// </summary>
public static class EffectivePermissions
{
    public static IReadOnlySet<string> For(User user, Membership? activeMembership)
    {
        ArgumentNullException.ThrowIfNull(user);

        var permissions = new HashSet<string>(StringComparer.Ordinal);
        if (activeMembership is { IsActive: true })
        {
            permissions.UnionWith(activeMembership.Permissions());
        }

        if (user.PlatformRole is { } role)
        {
            permissions.UnionWith(Roles.PermissionsFor([role], Roles.Platform));
        }

        return permissions;
    }
}
