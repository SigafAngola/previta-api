using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;

namespace Previta.Application.Identity.Login;

/// <summary>Iniciar sessão com email e password.</summary>
public sealed record LoginCommand(string? Email, string? Password, string? UserAgent) : ICommand<TokenPair>, IAllowAnonymous;
