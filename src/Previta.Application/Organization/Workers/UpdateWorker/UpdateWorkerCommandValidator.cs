using FluentValidation;
using Previta.Domain.Organization.Workers;

namespace Previta.Application.Organization.Workers.UpdateWorker;

internal sealed class UpdateWorkerCommandValidator : AbstractValidator<UpdateWorkerCommand>
{
    public UpdateWorkerCommandValidator()
    {
        RuleFor(c => c.FullName).NotEmpty().WithMessage("O nome é obrigatório.").MaximumLength(Worker.FullNameMaxLength);
        RuleFor(c => c.DocumentNumber).MaximumLength(Worker.DocumentNumberMaxLength);
        RuleFor(c => c.JobTitle).MaximumLength(Worker.JobTitleMaxLength);
    }
}
