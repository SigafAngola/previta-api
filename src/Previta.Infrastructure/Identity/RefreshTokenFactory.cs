using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Previta.Application.Identity.Ports;

namespace Previta.Infrastructure.Identity;

/// <summary>
/// Refresh token opaco de 256 bits (base64url). Só o SHA-256 é guardado.
/// </summary>
internal sealed class RefreshTokenFactory : IRefreshTokenFactory
{
    public (string RawToken, byte[] Hash) Create()
    {
        var raw = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        return (raw, Hash(raw));
    }

    public byte[] Hash(string rawToken) => SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
}
