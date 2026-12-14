namespace Previta.Application.Identity.Ports;

/// <summary>Porta para gerar refresh tokens aleatórios e calcular o hash que fica gravado.</summary>
public interface IRefreshTokenFactory
{
    (string RawToken, byte[] Hash) Create();

    byte[] Hash(string rawToken);
}
