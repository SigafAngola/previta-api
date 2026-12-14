using FluentValidation;

namespace Previta.Application.Support.GetErrorReport;

internal sealed class GetErrorReportQueryValidator : AbstractValidator<GetErrorReportQuery>
{
    public GetErrorReportQueryValidator() =>
        RuleFor(q => q.Reference)
            .NotEmpty().WithMessage("Indique a referência.")
            .MaximumLength(64)
            .Matches("^[A-Za-z0-9._:-]+$").WithMessage("A referência só tem letras, dígitos e os sinais . _ : -");
}
