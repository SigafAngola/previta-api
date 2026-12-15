using System.Security.Cryptography;
using Previta.Application.Abstractions.Auditing;
using Previta.Application.Abstractions.Messaging;
using Previta.Application.Abstractions.Persistence;
using Previta.Application.Clinical.ExamTypes.LoadDefaultExamTypes;
using Previta.Application.Common;
using Previta.Application.Identity.Ports;
using Previta.Application.Platform.Tenants.Ports;
using Previta.Domain.Identity;
using Previta.Domain.Platform.Tenants;

namespace Previta.Application.Identity.Register;

/// <summary>
/// Cria organização, utilizador, membership ADMIN e sessão numa única gravação: ou fica tudo, ou nada. Depois de
/// gravada, a organização recebe o catálogo clínico base (<see cref="ITenantDefaults"/>).
/// Um email já registado é recusado (409) em vez de anexar a conta existente a uma organização nova.
/// </summary>
internal sealed class RegisterCommandHandler(
    ITenantRepository tenants,
    IUserRepository users,
    IMembershipRepository memberships,
    ISessionRepository sessions,
    IPasswordHasher passwords,
    IAccessTokenIssuer accessTokens,
    IRefreshTokenFactory refreshTokens,
    ITenantDefaults defaults,
    IAuditWriter audit,
    IUnitOfWork unitOfWork,
    AuthOptions options,
    TimeProvider clock) : ICommandHandler<RegisterCommand, TokenPair>
{
    public const string AuditAction = "auth.register";
    private const string SuffixAlphabet = "abcdefghijkmnpqrstuvwxyz23456789";

    public async Task<UseCaseResult<TokenPair>> HandleAsync(RegisterCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var email = EmailAddress.Create(request.Email);
        if (email.IsFailure)
        {
            return email.Error;
        }

        if (await users.GetByEmailAsync(email.Value, cancellationToken) is not null)
        {
            return IdentityErrors.EmailTaken;
        }

        var code = TenantCode.FromName(request.OrganizationName, RandomSuffix());
        if (await tenants.CodeExistsAsync(code, cancellationToken))
        {
            code = TenantCode.FromName(request.OrganizationName, RandomSuffix());
        }

        var tenant = Tenant.Create(Guid.CreateVersion7(), request.OrganizationName, code.Value);
        if (tenant.IsFailure)
        {
            return tenant.Error;
        }

        var user = User.Create(Guid.CreateVersion7(), request.Email, request.DisplayName, passwords.Hash(request.Password!));
        if (user.IsFailure)
        {
            return user.Error;
        }

        var membership = Membership.Create(Guid.CreateVersion7(), tenant.Value.Id, user.Value.Id, [Roles.TenantAdmin], []);
        if (membership.IsFailure)
        {
            return membership.Error;
        }

        var now = clock.GetUtcNow();
        user.Value.RecordSuccessfulLogin(now);
        var session = Session.Start(Guid.CreateVersion7(), user.Value.Id, now, options.SessionAbsoluteLifetime, request.UserAgent);
        var (raw, hash) = refreshTokens.Create();
        var refresh = session.IssueRefreshToken(Guid.CreateVersion7(), hash, now, options.RefreshTokenLifetime);

        tenants.Add(tenant.Value);
        users.Add(user.Value);
        memberships.Add(membership.Value);
        sessions.Add(session);

        // As verificações acima não são atómicas: as constraints únicas (email, código) decidem numa corrida.
        if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
        {
            return IdentityErrors.EmailTaken;
        }

        await audit.WriteAsync(
            new AuditEntry(AuditAction, AuditOutcomes.Success, tenant.Value.Id, user.Value.Id, "tenant", tenant.Value.Id),
            cancellationToken);

        // A organização nasce com o catálogo clínico base; o resto (empresas, trabalhadores) é criado na aplicação.
        var added = await defaults.EnsureAsync(tenant.Value.Id, cancellationToken);
        if (added > 0)
        {
            await audit.WriteAsync(
                new AuditEntry(LoadDefaultExamTypesCommand.AuditAction, AuditOutcomes.Success, tenant.Value.Id, user.Value.Id, "exam_type", null, $"added={added}"),
                cancellationToken);
        }

        var access = accessTokens.Issue(user.Value, session, now);
        return UseCaseResult<TokenPair>.Success(new TokenPair(access.Value, access.ExpiresAt, raw, refresh.ExpiresAt, session.Id));
    }

    private static string RandomSuffix() => RandomNumberGenerator.GetString(SuffixAlphabet, 4);
}
