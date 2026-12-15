using FluentValidation;

namespace Previta.Application.Organization.Workers.CreateWorker;

internal sealed class CreateWorkerCommandValidator : WorkerProfileValidator<CreateWorkerCommand>
{
    public CreateWorkerCommandValidator()
    {
        RuleFor(c => c.CompanyId).NotEmpty().WithMessage("Indique a empresa.");
    }
}
