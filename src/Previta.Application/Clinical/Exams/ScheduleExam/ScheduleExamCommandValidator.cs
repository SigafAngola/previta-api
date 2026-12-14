using FluentValidation;

namespace Previta.Application.Clinical.Exams.ScheduleExam;

internal sealed class ScheduleExamCommandValidator : AbstractValidator<ScheduleExamCommand>
{
    public ScheduleExamCommandValidator()
    {
        RuleFor(c => c.ScheduledFor).NotNull().WithMessage("Indique a data e a hora.");
    }
}
