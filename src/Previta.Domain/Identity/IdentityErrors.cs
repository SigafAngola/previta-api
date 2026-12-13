using Previta.Domain.Common;

namespace Previta.Domain.Identity;

public static class IdentityErrors
{
    // Mensagem única para credenciais erradas, conta bloqueada ou inexistente: não revela se o utilizador existe.
    public static readonly Error InvalidCredentials =
        new("AUTH.INVALID_CREDENTIALS", "Credenciais inválidas.", ErrorType.Unauthorized);

    public static readonly Error InvalidRefreshToken =
        new("AUTH.INVALID_REFRESH_TOKEN", "Sessão inválida ou expirada.", ErrorType.Unauthorized);

    public static readonly Error EmailInvalid =
        Error.Validation("IDENTITY.USER.EMAIL_INVALID", "O email é inválido.");

    public static readonly Error DisplayNameInvalid =
        Error.Validation("IDENTITY.USER.DISPLAY_NAME_INVALID", "O nome é obrigatório e tem no máximo 200 caracteres.");

    public static readonly Error UnknownRole =
        Error.Validation("IDENTITY.MEMBERSHIP.UNKNOWN_ROLE", "Um ou mais papéis não existem ou não podem ser atribuídos num tenant.");

    public static readonly Error RolesRequired =
        Error.Validation("IDENTITY.MEMBERSHIP.ROLES_REQUIRED", "Indique pelo menos um papel.");

    public static readonly Error MembershipExists =
        Error.Conflict("IDENTITY.MEMBERSHIP.EXISTS", "O utilizador já é membro deste tenant.");

    public static readonly Error SessionNotFound =
        Error.NotFound("IDENTITY.SESSION.NOT_FOUND", "A sessão não existe.");

    public static readonly Error PasswordTooWeak =
        Error.Validation("IDENTITY.USER.PASSWORD_WEAK", "A password tem de ter pelo menos 12 caracteres.");

    // Código errado, expirado, já usado ou email sem conta: a mesma resposta, para não revelar se a conta existe.
    public static readonly Error InvalidResetCode =
        Error.Validation("AUTH.PASSWORD_RESET.INVALID_CODE", "O código é inválido ou expirou. Peça um código novo.");

    public static readonly Error InvalidResetToken =
        Error.Validation("AUTH.PASSWORD_RESET.INVALID_TOKEN", "O pedido de redefinição é inválido ou expirou. Comece de novo.");
}
