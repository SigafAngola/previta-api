namespace Previta.Domain.Common;

public enum ErrorType
{
    Failure,
    Validation,
    Unauthorized,
    NotFound,
    Conflict,
    Forbidden,
    Unprocessable,

    /// <summary>A versão indicada em If-Match já não é a actual (HTTP 412).</summary>
    PreconditionFailed,
}
