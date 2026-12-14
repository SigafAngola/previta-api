using FluentValidation;

namespace Previta.Application.Clinical.Exams.AddExamItem;

internal sealed class AddExamItemCommandValidator : AbstractValidator<AddExamItemCommand>
{
    public AddExamItemCommandValidator()
    {
        RuleFor(c => c.ExamTypeId).NotEmpty().WithMessage("Escolha o exame complementar.");
    }
}
