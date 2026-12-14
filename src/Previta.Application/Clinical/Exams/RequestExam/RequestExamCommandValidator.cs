using FluentValidation;
using Previta.Domain.Clinical.Exams;

namespace Previta.Application.Clinical.Exams.RequestExam;

internal sealed class RequestExamCommandValidator : AbstractValidator<RequestExamCommand>
{
    public RequestExamCommandValidator()
    {
        RuleFor(c => c.WorkerId).NotEmpty().WithMessage("Indique o trabalhador.");
        RuleFor(c => c.Kind).NotEmpty().WithMessage("Indique o tipo de exame.").IsEnumName(typeof(ExamKind), caseSensitive: false);
        RuleFor(c => c.ExamTypeIds).NotEmpty().WithMessage("Escolha pelo menos um exame complementar.");
        RuleFor(c => c.ExamTypeIds!.Count).LessThanOrEqualTo(OccupationalExam.MaxItems).When(c => c.ExamTypeIds is not null)
            .WithName("ExamTypeIds").WithMessage("No máximo 30 exames complementares.");
    }
}
