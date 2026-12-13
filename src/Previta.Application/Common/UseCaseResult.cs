using Previta.Domain.Common;

namespace Previta.Application.Common;

/// <summary>
/// Resultado de um caso de uso: valor, erro de negócio ou erros de validação por campo.
/// </summary>
public sealed class UseCaseResult<T>
{
    private readonly T? _value;

    private UseCaseResult(T? value, Error? error, IReadOnlyDictionary<string, string[]>? fieldErrors)
    {
        _value = value;
        Error = error;
        FieldErrors = fieldErrors;
    }

    public bool IsSuccess => Error is null;

    public Error? Error { get; }

    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; }

    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("Não é possível ler o valor de um resultado com erro.");

    public static UseCaseResult<T> Success(T value) => new(value, null, null);

    public static UseCaseResult<T> Failure(Error error) => new(default, error, null);

    public static UseCaseResult<T> Invalid(ValidationError validation)
    {
        ArgumentNullException.ThrowIfNull(validation);
        return new(default, validation.Error, validation.Fields);
    }

    public static implicit operator UseCaseResult<T>(Error error) => Failure(error);
}
