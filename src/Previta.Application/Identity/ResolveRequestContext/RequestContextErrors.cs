using Previta.Domain.Common;

namespace Previta.Application.Identity.ResolveRequestContext;

public static class RequestContextErrors
{
    public static readonly Error SessionRevoked =
        new("AUTH.SESSION_REVOKED", "A sessão terminou. Inicie sessão novamente.", ErrorType.Unauthorized);

    public static readonly Error NotMember =
        Error.Forbidden("TENANT.NOT_MEMBER", "Não tem acesso a este tenant.");

    public static readonly Error TenantInactive =
        Error.Forbidden("TENANT.INACTIVE", "O tenant não está activo.");
}
