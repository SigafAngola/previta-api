using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;

namespace Previta.Application.Identity.LogoutAll;

/// <summary>Terminar todas as sessões activas do utilizador. Devolve quantas foram terminadas.</summary>
public sealed record LogoutAllCommand : ICommand<int>, IRequireAuthenticatedUser;
