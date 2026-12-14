using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;

namespace Previta.Application.Identity.ResolveRequestContext;

/// <summary>
/// Estabelecer o contexto de um pedido autenticado: confirma na base de dados que a sessão e o utilizador
/// continuam activos e escolhe o tenant activo. <see cref="RequestedTenant"/> (header <c>X-Tenant-Id</c>) só
/// selecciona entre as memberships activas do próprio utilizador; um tenant forjado é recusado.
/// É o passo que cria a identidade do pedido, por isso não passa pela autorização.
/// </summary>
public sealed record ResolveRequestContextCommand(
    Guid UserId,
    Guid SessionId,
    string? RequestedTenant,
    bool AllowSuspendedTenant = false) : ICommand, IAllowAnonymous;
