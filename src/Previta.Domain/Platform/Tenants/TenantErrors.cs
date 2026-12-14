using Previta.Domain.Common;

namespace Previta.Domain.Platform.Tenants;

public static class TenantErrors
{
    public static readonly Error NameInvalid =
        Error.Validation("PLATFORM.TENANT.NAME_INVALID", $"O nome é obrigatório e tem no máximo {Tenant.NameMaxLength} caracteres.");

    public static readonly Error NotFound =
        Error.NotFound("PLATFORM.TENANT.NOT_FOUND", "O tenant não existe.");

    public static readonly Error CodeTaken =
        Error.Conflict("PLATFORM.TENANT.CODE_TAKEN", "Já existe um tenant com este código.");

    public static readonly Error AlreadySuspended =
        Error.Conflict("PLATFORM.TENANT.ALREADY_SUSPENDED", "O tenant já está suspenso.");

    public static readonly Error NotSuspended =
        Error.Conflict("PLATFORM.TENANT.NOT_SUSPENDED", "O tenant não está suspenso.");
}
