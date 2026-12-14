using FluentValidation;
using Previta.Domain.Identity;

namespace Previta.Application.Identity;

/// <summary>
/// Dados de um novo membro (<c>AddMember</c>). Nunca inclui o tenant: esse vem do contexto autenticado (sem mass assignment).
/// </summary>
public interface IMemberRegistration
{
    string? Email { get; }

    string? DisplayName { get; }

    string? InitialPassword { get; }

    IReadOnlyList<string>? Roles { get; }

    IReadOnlyList<Guid>? CompanyScope { get; }
}

/// <summary>Limites de entrada comuns aos pedidos que definem papéis e âmbito de um membro.</summary>
internal static class MemberLimits
{
    public const int MaxCompanyScope = 100;
}

/// <summary>Regras de entrada dos pedidos de adição de membros.</summary>
internal abstract class MemberRegistrationValidator<T> : AbstractValidator<T>
    where T : IMemberRegistration
{

    protected MemberRegistrationValidator(AuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        RuleFor(c => c.Email).NotEmpty().MaximumLength(EmailAddress.MaxLength);
        RuleFor(c => c.DisplayName).NotEmpty().MaximumLength(User.DisplayNameMaxLength);
        RuleFor(c => c.InitialPassword).NotEmpty().MinimumLength(options.MinPasswordLength).MaximumLength(1024);
        RuleFor(c => c.Roles).NotEmpty();
        RuleFor(c => c.CompanyScope).Must(s => s is null || s.Count <= MemberLimits.MaxCompanyScope);
    }
}
