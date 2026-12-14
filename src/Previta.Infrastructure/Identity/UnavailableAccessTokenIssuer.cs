using Previta.Application.Identity.Ports;
using Previta.Domain.Identity;

namespace Previta.Infrastructure.Identity;

/// <summary>
/// Reserva para hosts que não autenticam (Worker, Migrator): só a API tem a chave JWT e regista o emissor real
/// com <see cref="DependencyInjection.AddAccessTokenIssuer"/>. Falha alto se um destes hosts tentar emitir um token.
/// </summary>
internal sealed class UnavailableAccessTokenIssuer : IAccessTokenIssuer
{
    public AccessToken Issue(User user, Session session, DateTimeOffset now) =>
        throw new InvalidOperationException("Este host não emite access tokens: só a API (AddAccessTokenIssuer).");
}
