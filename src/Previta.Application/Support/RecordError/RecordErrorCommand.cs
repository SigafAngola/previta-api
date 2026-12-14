using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;

namespace Previta.Application.Support.RecordError;

/// <summary>
/// Registar uma resposta de erro para suporte. Enviado pela borda (API) depois de o pedido falhar; a organização e o
/// utilizador vêm do contexto do pedido, nunca do cliente.
/// </summary>
/// <param name="ClaimedUserId">Utilizador do token quando a resolução do contexto falhou (ex.: TENANT.NOT_MEMBER).</param>
public sealed record RecordErrorCommand(
    string Reference,
    int Status,
    string Code,
    string Message,
    string Method,
    string Path,
    Guid? ClaimedUserId) : ICommand<Unit>, IAllowAnonymous;
