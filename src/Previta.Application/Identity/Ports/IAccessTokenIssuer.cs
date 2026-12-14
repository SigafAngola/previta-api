using Previta.Domain.Identity;

namespace Previta.Application.Identity.Ports;

/// <summary>Porta para a emissão de access tokens (JWT em Infrastructure).</summary>
public interface IAccessTokenIssuer
{
    AccessToken Issue(User user, Session session, DateTimeOffset now);
}

public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);
