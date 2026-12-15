using FluentValidation;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers;

/// <summary>Dados pessoais de um trabalhador num pedido de admissão ou alteração. Gender: Male ou Female.</summary>
public interface IWorkerProfileInput
{
    string? FullName { get; }

    string? DocumentNumber { get; }

    string? JobTitle { get; }

    string? Gender { get; }

    DateOnly? BirthDate { get; }

    string? Address { get; }

    string? Phone { get; }

    string? Email { get; }

    string? EmployeeNumber { get; }
}

internal static class WorkerProfileInput
{
    /// <summary>Converte o pedido no perfil do domínio (o género já foi validado).</summary>
    public static WorkerProfile ToProfile(this IWorkerProfileInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        Gender? gender = Enum.TryParse<Gender>(input.Gender?.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : null;
        return new WorkerProfile(input.FullName, input.DocumentNumber, input.JobTitle, gender, input.BirthDate, input.Address, input.Phone, input.Email, input.EmployeeNumber);
    }

    /// <summary>Hoje em Luanda (UTC+1), para validar a idade.</summary>
    public static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(1)).DateTime);
}

/// <summary>Regras de entrada comuns à admissão e à alteração; o domínio confirma (idade, formatos).</summary>
internal abstract class WorkerProfileValidator<T> : AbstractValidator<T>
    where T : IWorkerProfileInput
{
    protected WorkerProfileValidator()
    {
        RuleFor(c => c.FullName).NotEmpty().WithMessage("O nome é obrigatório.").MaximumLength(Worker.FullNameMaxLength);
        RuleFor(c => c.DocumentNumber).NotEmpty().WithMessage("O número do BI é obrigatório.").MaximumLength(Worker.DocumentNumberMaxLength);
        RuleFor(c => c.Gender)
            .NotEmpty().WithMessage("O género é obrigatório.")
            .Must(g => g is null || (Enum.TryParse<Gender>(g.Trim(), ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)))
            .WithMessage("Género inválido: Male ou Female.");
        RuleFor(c => c.BirthDate).NotNull().WithMessage("A data de nascimento é obrigatória.");
        RuleFor(c => c.Address).NotEmpty().WithMessage("A morada é obrigatória.").MaximumLength(Worker.AddressMaxLength);
        RuleFor(c => c.JobTitle).MaximumLength(Worker.JobTitleMaxLength);
        RuleFor(c => c.Phone).MaximumLength(Worker.PhoneMaxLength);
        RuleFor(c => c.Email).MaximumLength(Worker.EmailMaxLength);
        RuleFor(c => c.EmployeeNumber).MaximumLength(Worker.EmployeeNumberMaxLength);
    }
}
