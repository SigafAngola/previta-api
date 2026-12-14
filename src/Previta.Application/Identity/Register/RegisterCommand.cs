using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;

namespace Previta.Application.Identity.Register;

/// <summary>
/// Registo público (ADR-022): cria uma organização, a conta de quem se regista e a sua membership ADMIN, e inicia
/// sessão. Não há equipa de plataforma: cada organização é gerida pelos seus administradores.
/// </summary>
public sealed record RegisterCommand(
    string? OrganizationName,
    string? DisplayName,
    string? Email,
    string? Password,
    string? UserAgent) : ICommand<TokenPair>, IAllowAnonymous;
