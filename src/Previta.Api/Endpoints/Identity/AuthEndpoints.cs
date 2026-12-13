using Previta.Api.Http;
using Previta.Api.Security;
using Previta.Application.Identity;

namespace Previta.Api.Endpoints.Identity;

internal static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this RouteGroupBuilder api)
    {
        var group = api.MapGroup("/auth").WithTags("Autenticação");

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingSetup.AuthPolicy)
            .WithSummary("Inicia sessão com email e password; devolve access token (10 min) e refresh token.")
            .Produces<TokenPair>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/refresh", RefreshAsync)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingSetup.AuthPolicy)
            .WithSummary("Troca o refresh token por um novo par. Cada refresh token só pode ser usado uma vez.")
            .Produces<TokenPair>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/logout", LogoutAsync)
            .RequireAuthorization()
            .WithSummary("Termina a sessão actual.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPost("/logout-all", LogoutAllAsync)
            .RequireAuthorization()
            .WithSummary("Termina todas as sessões do utilizador.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapGet("/me", MeAsync)
            .RequireAuthorization()
            .WithSummary("Utilizador autenticado, memberships e permissões efectivas no tenant activo.")
            .Produces<MeDto>();

        group.MapGet("/sessions", SessionsAsync)
            .RequireAuthorization()
            .WithSummary("Sessões activas do utilizador.")
            .Produces<IReadOnlyList<SessionDto>>();

        group.MapDelete("/sessions/{id:guid}", RevokeSessionAsync)
            .RequireAuthorization()
            .WithSummary("Termina uma sessão do próprio utilizador.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> LoginAsync(LoginRequest request, LoginHandler handler, HttpContext http, CancellationToken ct)
    {
        var result = await handler.HandleAsync(new LoginCommand(request.Email, request.Password, http.Request.Headers.UserAgent.ToString()), ct);
        return result.ToHttp(Results.Ok);
    }

    private static async Task<IResult> RefreshAsync(RefreshRequest request, RefreshHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(new RefreshCommand(request.RefreshToken), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> LogoutAsync(SessionHandlers handler, CancellationToken ct) =>
        (await handler.LogoutAsync(ct)).ToHttp(_ => Results.NoContent());

    private static async Task<IResult> LogoutAllAsync(SessionHandlers handler, CancellationToken ct) =>
        (await handler.LogoutAllAsync(ct)).ToHttp(_ => Results.NoContent());

    private static async Task<IResult> MeAsync(GetMeHandler handler, CancellationToken ct) =>
        (await handler.HandleAsync(ct)).ToHttp(Results.Ok);

    private static async Task<IResult> SessionsAsync(SessionHandlers handler, CancellationToken ct) =>
        (await handler.ListAsync(ct)).ToHttp(Results.Ok);

    private static async Task<IResult> RevokeSessionAsync(Guid id, SessionHandlers handler, CancellationToken ct) =>
        (await handler.RevokeAsync(id, ct)).ToHttp(_ => Results.NoContent());
}

internal sealed record LoginRequest(string? Email, string? Password);

internal sealed record RefreshRequest(string? RefreshToken);
