using Previta.Domain.Common;

namespace Previta.Domain.Platform.Tenants;

/// <summary>
/// Organização que contrata a PREVITA (ADR-004): um prestador SHST ou uma empresa com serviço interno.
/// Company e HealthcareProvider vivem dentro do tenant e são modelados nos seus próprios contextos.
/// </summary>
public sealed class Tenant : AggregateRoot
{
    public const int NameMaxLength = 200;

    private Tenant(Guid id, string name, TenantCode code)
        : base(id)
    {
        Name = name;
        Code = code;
        Status = TenantStatus.Active;
    }

    // Construtor para materialização pelo ORM.
    private Tenant()
    {
        Name = string.Empty;
        Code = null!;
    }

    public string Name { get; private set; }

    public TenantCode Code { get; private set; }

    public TenantStatus Status { get; private set; }

    public static Result<Tenant> Create(Guid id, string? name, string? code)
    {
        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length is 0 or > NameMaxLength)
        {
            return Error.Validation(
                "PLATFORM.TENANT.NAME_INVALID",
                $"O nome é obrigatório e tem no máximo {NameMaxLength} caracteres.");
        }

        var codeResult = TenantCode.Create(code);
        if (codeResult.IsFailure)
        {
            return codeResult.Error;
        }

        return new Tenant(id, trimmedName, codeResult.Value);
    }

    /// <summary>
    /// Suspende o tenant. Nunca apaga dados nem levanta retenção clínica (ADR-017).
    /// </summary>
    public Result Suspend()
    {
        if (Status == TenantStatus.Suspended)
        {
            return Result.Failure(TenantErrors.AlreadySuspended);
        }

        Status = TenantStatus.Suspended;
        return Result.Success();
    }

    public Result Reactivate()
    {
        if (Status != TenantStatus.Suspended)
        {
            return Result.Failure(TenantErrors.NotSuspended);
        }

        Status = TenantStatus.Active;
        return Result.Success();
    }
}
