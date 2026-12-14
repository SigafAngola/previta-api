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
        Error.Validation("IDENTITY.MEMBERSHIP.UNKNOWN_ROLE", "O papel não existe. Use um dos papéis de organização (por exemplo TENANT_ADMIN, COMPANY_ADMIN ou OCCUPATIONAL_TECHNICIAN).");

    public static readonly Error RolesRequired =
        Error.Validation("IDENTITY.MEMBERSHIP.ROLES_REQUIRED", "Indique um papel.");

    public static readonly Error SingleRole =
        Error.Validation("IDENTITY.MEMBERSHIP.SINGLE_ROLE", "Cada membro tem um único papel (ADMIN, MANAGER, USER, DOCTOR, NURSE ou TECHNICIAN).");

    public static readonly Error AdminScopeNotAllowed =
        Error.Validation("IDENTITY.MEMBERSHIP.ADMIN_SCOPE", "Um administrador tem acesso a todas as empresas: não indique empresas.");

    public static readonly Error ManagerScopeRequired =
        Error.Validation("IDENTITY.MEMBERSHIP.MANAGER_SCOPE_REQUIRED", "Um gestor tem de ficar associado a pelo menos uma empresa.");

    public static readonly Error ScopeOutsideOwn =
        Error.Forbidden("IDENTITY.MEMBERSHIP.SCOPE_OUTSIDE_OWN", "Só pode dar acesso às empresas que gere, e nunca a todas as empresas.");

    public static readonly Error ClinicalRoleAdminOnly =
        Error.Forbidden("IDENTITY.MEMBERSHIP.CLINICAL_ROLE_ADMIN_ONLY", "Só um administrador atribui papéis clínicos (médico, enfermeiro, técnico).");

    public static readonly Error EmailTaken =
        Error.Conflict("IDENTITY.USER.EMAIL_TAKEN", "Já existe uma conta com este email. Inicie sessão ou use outro email.");

    public static readonly Error MembershipExists =
        Error.Conflict("IDENTITY.MEMBERSHIP.EXISTS", "O utilizador já é membro deste tenant.");

    public static readonly Error MembershipNotFound =
        Error.NotFound("IDENTITY.MEMBERSHIP.NOT_FOUND", "O membro não existe.");

    public static readonly Error MembershipRevoked =
        Error.Conflict("IDENTITY.MEMBERSHIP.REVOKED", "Esta membership já foi revogada.");

    public static readonly Error CannotChangeOwnMembership =
        Error.Unprocessable("IDENTITY.MEMBERSHIP.SELF_CHANGE", "Não pode alterar nem revogar a sua própria membership.");

    public static readonly Error CurrentPasswordInvalid =
        Error.Validation("IDENTITY.USER.CURRENT_PASSWORD_INVALID", "A password actual está errada.");

    public static readonly Error PasswordUnchanged =
        Error.Validation("IDENTITY.USER.PASSWORD_UNCHANGED", "A nova password tem de ser diferente da actual.");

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
