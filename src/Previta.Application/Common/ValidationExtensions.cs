using FluentValidation.Results;
using Previta.Domain.Common;

namespace Previta.Application.Common;

public static class ValidationExtensions
{
    public const string ValidationErrorCode = "VALIDATION.FAILED";

    /// <summary>
    /// Converte o resultado do FluentValidation num erro de validação com os campos inválidos.
    /// </summary>
    public static ValidationError ToError(this ValidationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var fields = result.Errors
            .GroupBy(e => e.PropertyName, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray(), StringComparer.Ordinal);

        return new ValidationError(fields);
    }
}

/// <summary>
/// Erros de validação por campo. Exposto como ProblemDetails com a colecção <c>errors</c>.
/// </summary>
public sealed class ValidationError
{
    public ValidationError(IReadOnlyDictionary<string, string[]> fields)
    {
        Fields = fields;
    }

    public IReadOnlyDictionary<string, string[]> Fields { get; }

    public Error Error { get; } = Error.Validation(ValidationExtensions.ValidationErrorCode, "Um ou mais campos são inválidos.");
}
