using FluentValidation;
using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Clinical.Exams.CancelExam;

internal sealed class CancelExamCommandValidator : AbstractValidator<CancelExamCommand>
{
    public CancelExamCommandValidator()
    {
        RuleFor(c => c.Reason).NotEmpty().WithMessage("Indique o motivo.").MaximumLength(OccupationalExam.CancellationReasonMaxLength);
    }
}
