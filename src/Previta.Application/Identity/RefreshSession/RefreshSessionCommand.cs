using Previta.Application.Abstractions.Messaging;
using Previta.Application.Security;

namespace Previta.Application.Identity.RefreshSession;

/// <summary>
/// Trocar um refresh token por um novo par. Sem validador de campos de propósito: qualquer token inválido
/// recebe a mesma resposta 401, sem detalhe.
/// </summary>
public sealed record RefreshSessionCommand(string? RefreshToken) : ICommand<TokenPair>, IAllowAnonymous;
