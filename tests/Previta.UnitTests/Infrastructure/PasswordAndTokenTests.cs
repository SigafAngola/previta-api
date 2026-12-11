using Previta.Infrastructure.Identity;

namespace Previta.UnitTests.Infrastructure;

public sealed class PasswordAndTokenTests
{
    [Fact]
    public void Argon2id_verifica_a_password_certa_e_rejeita_a_errada()
    {
        var hasher = new Argon2PasswordHasher();
        var hash = hasher.Hash("Uma-Password-Longa-1");

        Assert.StartsWith("argon2id$v=19$m=19456,t=2,p=1$", hash, StringComparison.Ordinal);
        Assert.True(hasher.Verify("Uma-Password-Longa-1", hash));
        Assert.False(hasher.Verify("uma-password-longa-1", hash));
        Assert.NotEqual(hash, hasher.Hash("Uma-Password-Longa-1"));
        Assert.False(hasher.Verify("x", "formato-invalido"));
    }

    [Fact]
    public void Refresh_token_e_aleatorio_e_so_o_hash_e_comparavel()
    {
        var factory = new RefreshTokenFactory();
        var (raw1, hash1) = factory.Create();
        var (raw2, _) = factory.Create();

        Assert.NotEqual(raw1, raw2);
        Assert.Equal(43, raw1.Length);
        Assert.Equal(hash1, factory.Hash(raw1));
        Assert.Equal(32, hash1.Length);
    }
}
