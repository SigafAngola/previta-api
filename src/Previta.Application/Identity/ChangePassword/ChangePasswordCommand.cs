using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;

namespace Previta.Application.Identity.ChangePassword;

/// <summary>
/// Mudar a própria password. Exige a actual; termina as outras sessões do utilizador (fica só a deste pedido).
/// </summary>
public sealed record ChangePasswordCommand(string? CurrentPassword, string? NewPassword) : ICommand, IRequireAuthenticatedUser;
