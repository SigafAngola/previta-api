using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Previta.Infrastructure;
using Previta.Infrastructure.Identity;

namespace Previta.Api.Security;

internal static class AuthenticationSetup
{
    /// <summary>
    /// JWT Bearer: assinatura, emissor, audiência e validade verificados; tolerância de relógio de 30 s.
    /// A validade da sessão e o tenant são verificados depois, pelo <see cref="TenantContextMiddleware"/>.
    /// </summary>
    public static IServiceCollection AddPrevitaAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        var key = jwt.CreateKey();

        services.AddAccessTokenIssuer(jwt);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = key,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });

        services.AddAuthorization();
        return services;
    }
}
