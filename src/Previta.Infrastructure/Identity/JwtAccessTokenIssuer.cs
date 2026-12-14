using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Previta.Application.Identity;
using Previta.Application.Identity.Ports;
using Previta.Domain.Identity;

namespace Previta.Infrastructure.Identity;

/// <summary>
/// Access token JWT curto, com o mínimo de claims: utilizador (sub) e sessão (sid).
/// Papéis, permissões e tenant não vão no token: são resolvidos por pedido na base de dados,
/// para que revogações e alterações de papel tenham efeito imediato.
/// </summary>
internal sealed class JwtAccessTokenIssuer(JwtOptions jwt, AuthOptions auth) : IAccessTokenIssuer
{
    private readonly SigningCredentials _credentials = new(jwt.CreateKey(), SecurityAlgorithms.HmacSha256);

    public AccessToken Issue(User user, Session session, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(session);

        var expires = now.Add(auth.AccessTokenLifetime);
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expires.UtcDateTime,
            SigningCredentials = _credentials,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Sid, session.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.CreateVersion7().ToString()),
            ]),
        };

        return new AccessToken(new JsonWebTokenHandler().CreateToken(descriptor), expires);
    }
}
