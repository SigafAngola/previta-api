using Previta.Application.Common;
using Previta.Domain.Common;

namespace Previta.Api.Http;

internal static class UseCaseResultExtensions
{
    /// <summary>
    /// Traduz o resultado de um caso de uso em HTTP: sucesso pelo delegado, erro por ProblemDetails com código estável.
    /// </summary>
    public static IResult ToHttp<T>(this UseCaseResult<T> result, Func<T, IResult> onSuccess)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(onSuccess);

        if (result.IsSuccess)
        {
            return onSuccess(result.Value);
        }

        var error = result.Error!;
        var extensions = new Dictionary<string, object?> { ["code"] = error.Code };

        if (result.FieldErrors is { Count: > 0 } fields)
        {
            return Results.ValidationProblem(
                errors: fields,
                title: error.Message,
                type: TypeFor(error),
                extensions: extensions);
        }

        return Results.Problem(
            statusCode: StatusFor(error.Type),
            title: error.Message,
            type: TypeFor(error),
            extensions: extensions);
    }

    internal static int StatusFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.Unprocessable => StatusCodes.Status422UnprocessableEntity,
        ErrorType.PreconditionFailed => StatusCodes.Status412PreconditionFailed,
        ErrorType.Failure => StatusCodes.Status400BadRequest,
        _ => StatusCodes.Status500InternalServerError,
    };

    private static string TypeFor(Error error) => $"urn:previta:error:{error.Code.ToLowerInvariant()}";
}
