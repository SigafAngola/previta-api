using FluentValidation;

namespace Previta.Application.Identity.ChangePassword;

internal sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator(AuthOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        RuleFor(c => c.CurrentPassword).NotEmpty().MaximumLength(1024);
        RuleFor(c => c.NewPassword)
            .NotEmpty()
            .MinimumLength(options.MinPasswordLength).WithMessage($"A nova password tem de ter pelo menos {options.MinPasswordLength} caracteres.")
            .MaximumLength(1024);
    }
}
