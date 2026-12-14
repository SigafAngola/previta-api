using FluentValidation;
using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Clinical.Exams.RecordExamResult;

internal sealed class RecordExamResultCommandValidator : AbstractValidator<RecordExamResultCommand>
{
    public RecordExamResultCommandValidator()
    {
        RuleFor(c => c.Outcome).NotEmpty().WithMessage("Indique se o resultado é normal ou alterado.")
            .Must(o => o is not null && !o.Trim().Equals(nameof(ExamItemOutcome.Pending), StringComparison.OrdinalIgnoreCase))
            .WithMessage("Indique se o resultado é normal ou alterado.")
            .IsEnumName(typeof(ExamItemOutcome), caseSensitive: false);
        RuleFor(c => c.Result).MaximumLength(ExamItem.ResultMaxLength);
    }
}
