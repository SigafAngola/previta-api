using FluentValidation;
using Previta.Domain.Clinical.ExamTypes;

namespace Previta.Application.Clinical.ExamTypes.UpdateExamType;

internal sealed class UpdateExamTypeCommandValidator : AbstractValidator<UpdateExamTypeCommand>
{
    public UpdateExamTypeCommandValidator()
    {
        RuleFor(c => c.Name).NotEmpty().WithMessage("O nome é obrigatório.").MaximumLength(ExamType.NameMaxLength);
        RuleFor(c => c.Category).NotEmpty().WithMessage("Indique a categoria.").IsEnumName(typeof(ExamTypeCategory), caseSensitive: false);
    }
}
