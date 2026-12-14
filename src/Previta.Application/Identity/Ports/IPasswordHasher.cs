namespace Previta.Application.Identity.Ports;

/// <summary>Porta para o algoritmo de hash de passwords (Argon2id em Infrastructure).</summary>
public interface IPasswordHasher
{
    string Hash(string password);

    bool Verify(string password, string hash);

    /// <summary>Gasta o mesmo tempo que uma verificação real, para não revelar se o utilizador existe.</summary>
    void SimulateVerify();
}
