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

        var password = group.MapGroup("/password").AllowAnonymous().RequireRateLimiting(RateLimitingSetup.PasswordResetPolicy);

        password.MapPost("/forgot", ForgotPasswordAsync)
            .WithSummary("Passo 1 da recuperação: envia um código de 6 algarismos para o email, se tiver conta. Responde sempre 202.")
            .Produces<PasswordResetRequested>(StatusCodes.Status202Accepted)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        password.MapPost("/verify-code", VerifyResetCodeAsync)
            .WithSummary("Passo 2: confirma o código recebido por email e devolve um token de redefinição (15 min, uso único).")
            .Produces<PasswordResetToken>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        password.MapPost("/reset", ResetPasswordAsync)
            .WithSummary("Passo 3: grava a nova password com o token de redefinição. Termina todas as sessões do utilizador.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        return group;
    }

    private static async Task<IResult> ForgotPasswordAsync(ForgotPasswordRequest request, PasswordResetHandlers handler, CancellationToken ct) =>
        (await handler.RequestAsync(new RequestPasswordResetCommand(request.Email), ct)).ToHttp(r => Results.Accepted(value: r));

    private static async Task<IResult> VerifyResetCodeAsync(VerifyResetCodeRequest request, PasswordResetHandlers handler, CancellationToken ct) =>
        (await handler.VerifyCodeAsync(new VerifyPasswordResetCodeCommand(request.Email, request.Code), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> ResetPasswordAsync(ResetPasswordRequest request, PasswordResetHandlers handler, CancellationToken ct) =>
        (await handler.ResetAsync(new ResetPasswordCommand(request.ResetToken, request.NewPassword), ct)).ToHttp(_ => Results.NoContent());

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

internal sealed record ForgotPasswordRequest(string? Email);

internal sealed record VerifyResetCodeRequest(string? Email, string? Code);

internal sealed record ResetPasswordRequest(string? ResetToken, string? NewPassword);
