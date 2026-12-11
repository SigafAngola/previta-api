using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Previta.Infrastructure.Identity;

/// <summary>
/// Configuração do JWT (secção <c>Auth:Jwt</c>). A chave de assinatura vem de segredo do ambiente,
/// nunca do repositório, e tem pelo menos 256 bits.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Auth:Jwt";

    public string Issuer { get; set; } = "previta";

    public string Audience { get; set; } = "previta-api";

    public string SigningKey { get; set; } = string.Empty;

    public SymmetricSecurityKey CreateKey()
    {
        var bytes = Encoding.UTF8.GetBytes(SigningKey);
        if (bytes.Length < 32)
        {
            throw new InvalidOperationException("Auth:Jwt:SigningKey em falta ou com menos de 32 bytes.");
        }

        return new SymmetricSecurityKey(bytes);
    }
}
