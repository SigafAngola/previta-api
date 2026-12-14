using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;

namespace Previta.Application.Identity.Logout;

/// <summary>Terminar a sessão actual.</summary>
public sealed record LogoutCommand : ICommand, IRequireAuthenticatedUser;
