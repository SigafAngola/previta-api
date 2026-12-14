using FluentValidation;
using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Clinical.Exams.CompleteExam;

internal sealed class CompleteExamCommandValidator : AbstractValidator<CompleteExamCommand>
{
    public CompleteExamCommandValidator()
    {
        RuleFor(c => c.Aptitude).NotEmpty().WithMessage("Indique a aptidão.").IsEnumName(typeof(Aptitude), caseSensitive: false);
        RuleFor(c => c.ClinicalNotes).MaximumLength(OccupationalExam.ClinicalNotesMaxLength);
        RuleFor(c => c.Restrictions).MaximumLength(OccupationalExam.RestrictionsMaxLength);
        RuleFor(c => c.Recommendations).MaximumLength(OccupationalExam.RecommendationsMaxLength);
    }
}
