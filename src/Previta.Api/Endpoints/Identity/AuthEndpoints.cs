using Previta.Api.Http;
using Previta.Api.Security;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Identity;
using Previta.Application.Identity.ChangePassword;
using Previta.Application.Identity.GetMe;
using Previta.Application.Identity.ListSessions;
using Previta.Application.Identity.Login;
using Previta.Application.Identity.Logout;
using Previta.Application.Identity.LogoutAll;
using Previta.Application.Identity.RefreshSession;
using Previta.Application.Identity.Register;
using Previta.Application.Identity.RevokeSession;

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

        // Sem PUBLIC_REGISTRATION_ENABLED=true a rota nem existe (404): ninguém sem sessão cria organizações.
        if (((IEndpointRouteBuilder)api).ServiceProvider.GetRequiredService<AuthOptions>().PublicRegistrationEnabled)
        {
            group.MapPost("/register", RegisterAsync)
                .AllowAnonymous()
                .RequireRateLimiting(RateLimitingSetup.AuthPolicy)
                .WithSummary("Registo público: cria a organização e a conta de quem se regista (fica ADMIN) e inicia sessão.")
                .Produces<TokenPair>(StatusCodes.Status201Created)
                .ProducesValidationProblem()
                .ProducesProblem(StatusCodes.Status409Conflict)
                .ProducesProblem(StatusCodes.Status429TooManyRequests);
        }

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
            .WithSummary("Lista as sessões activas do utilizador. Ordenação: lastUsedAt (por omissão -lastUsedAt), startedAt, expiresAt. q pesquisa o User-Agent.")
            .Produces<PagedResult<SessionDto>>();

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

        group.MapPost("/change-password", ChangePasswordAsync)
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitingSetup.AuthPolicy)
            .WithSummary("Muda a própria password (exige a actual). As outras sessões do utilizador terminam.")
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

    private static async Task<IResult> ChangePasswordAsync(ChangePasswordRequest request, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new ChangePasswordCommand(request.CurrentPassword, request.NewPassword), ct)).ToHttp(_ => Results.NoContent());

    private static async Task<IResult> LoginAsync(LoginRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(new LoginCommand(request.Email, request.Password, http.Request.Headers.UserAgent.ToString()), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> RegisterAsync(RegisterRequest request, ISender sender, HttpContext http, CancellationToken ct) =>
        (await sender.SendAsync(
            new RegisterCommand(request.OrganizationName, request.DisplayName, request.Email, request.Password, http.Request.Headers.UserAgent.ToString()),
            ct))
            .ToHttp(tokens => Results.Created("/api/v1/auth/me", tokens));

    private static async Task<IResult> RefreshAsync(RefreshRequest request, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new RefreshSessionCommand(request.RefreshToken), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> LogoutAsync(ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new LogoutCommand(), ct)).ToHttp(_ => Results.NoContent());

    private static async Task<IResult> LogoutAllAsync(ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new LogoutAllCommand(), ct)).ToHttp(_ => Results.NoContent());

    private static async Task<IResult> MeAsync(ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new GetMeQuery(), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> SessionsAsync([AsParameters] ListParameters list, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new ListSessionsQuery(list.Page, list.PageSize, list.Sort, list.Q), ct)).ToHttp(Results.Ok);

    private static async Task<IResult> RevokeSessionAsync(Guid id, ISender sender, CancellationToken ct) =>
        (await sender.SendAsync(new RevokeSessionCommand(id), ct)).ToHttp(_ => Results.NoContent());
}

internal sealed record LoginRequest(string? Email, string? Password);

internal sealed record RefreshRequest(string? RefreshToken);

internal sealed record ForgotPasswordRequest(string? Email);

internal sealed record VerifyResetCodeRequest(string? Email, string? Code);

internal sealed record ResetPasswordRequest(string? ResetToken, string? NewPassword);

internal sealed record RegisterRequest(string? OrganizationName, string? DisplayName, string? Email, string? Password);

internal sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);
