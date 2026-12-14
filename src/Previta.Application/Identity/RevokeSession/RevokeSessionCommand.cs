using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;

namespace Previta.Application.Identity.RevokeSession;

/// <summary>Terminar uma sessão concreta do próprio utilizador (ex.: noutro dispositivo).</summary>
public sealed record RevokeSessionCommand(Guid SessionId) : ICommand, IRequireAuthenticatedUser;
