using FluentValidation;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers.CreateWorker;

internal sealed class CreateWorkerCommandValidator : AbstractValidator<CreateWorkerCommand>
{
    public CreateWorkerCommandValidator()
    {
        RuleFor(c => c.CompanyId).NotEmpty().WithMessage("Indique a empresa.");
        RuleFor(c => c.FullName).NotEmpty().WithMessage("O nome é obrigatório.").MaximumLength(Worker.FullNameMaxLength);
        RuleFor(c => c.DocumentNumber).MaximumLength(Worker.DocumentNumberMaxLength);
        RuleFor(c => c.JobTitle).MaximumLength(Worker.JobTitleMaxLength);
    }
}
