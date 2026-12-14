using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Previta.Application.Identity.Ports;

namespace Previta.Infrastructure.Identity;

/// <summary>
/// Código numérico gerado com RNG criptográfico. O hash é SHA-256 de "id do pedido:código": o mesmo código em
/// pedidos diferentes dá hashes diferentes. Com 6 algarismos o espaço é pequeno, por isso a protecção real é o
/// limite de tentativas por pedido, a validade curta e o rate limiting por IP.
/// </summary>
internal sealed class OneTimeCodeFactory : IOneTimeCodeFactory
{
    public (string Code, byte[] Hash) Create(Guid challengeId, int length)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(length, 4);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, 9);

        var max = (int)Math.Pow(10, length);
        var code = RandomNumberGenerator.GetInt32(0, max).ToString(new string('0', length), CultureInfo.InvariantCulture);
        return (code, Hash(challengeId, code));
    }

    public byte[] Hash(Guid challengeId, string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return SHA256.HashData(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{challengeId:N}:{code}")));
    }
}
