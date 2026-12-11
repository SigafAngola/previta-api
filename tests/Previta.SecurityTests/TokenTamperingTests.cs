using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Previta.SecurityTests;

/// <summary>
/// Tokens forjados, expirados ou sem assinatura são recusados antes de qualquer acesso à base de dados.
/// </summary>
public sealed class TokenTamperingTests : IClassFixture<SecureApiFactory>
{
    private readonly SecureApiFactory _factory;

    public TokenTamperingTests(SecureApiFactory factory)
    {
        _factory = factory;
    }

    public static TheoryData<string> BadTokens()
    {
        var now = DateTime.UtcNow;
        return new TheoryData<string>
        {
            Create(SecureApiFactory.SigningKey.Replace('0', '1'), "previta", "previta-api", now.AddMinutes(5)),
            Create(SecureApiFactory.SigningKey, "outro-emissor", "previta-api", now.AddMinutes(5)),
            Create(SecureApiFactory.SigningKey, "previta", "outra-api", now.AddMinutes(5)),
            Create(SecureApiFactory.SigningKey, "previta", "previta-api", now.AddMinutes(-5)),
            Unsigned(),
            "isto-nao-e-um-jwt",
        };
    }

    [Theory]
    [MemberData(nameof(BadTokens))]
    public async Task Token_invalido_devolve_401(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync("/api/v1/auth/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string Create(string key, string issuer, string audience, DateTime expires)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            NotBefore = expires.AddMinutes(-20),
            IssuedAt = expires.AddMinutes(-20),
            Expires = expires,
            Subject = new ClaimsIdentity([new Claim("sub", Guid.CreateVersion7().ToString()), new Claim("sid", Guid.CreateVersion7().ToString())]),
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256),
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }

    private static string Unsigned()
    {
        static string B64(string json) => Base64UrlEncoder.Encode(json);
        var exp = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds();
        return B64("{\"alg\":\"none\",\"typ\":\"JWT\"}") + "." + B64($"{{\"sub\":\"{Guid.CreateVersion7()}\",\"sid\":\"{Guid.CreateVersion7()}\",\"iss\":\"previta\",\"aud\":\"previta-api\",\"exp\":{exp}}}") + ".";
    }
}
