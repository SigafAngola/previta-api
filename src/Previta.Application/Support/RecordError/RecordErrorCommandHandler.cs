using Previta.Application.Abstractions.Messaging;
using Previta.Application.Common;
using Previta.Application.Security;
using Previta.Application.Support.Ports;

namespace Previta.Application.Support.RecordError;

internal sealed class RecordErrorCommandHandler(ITenantContext context, RequestSubject subject, IErrorReportWriter writer)
    : ICommandHandler<RecordErrorCommand, Unit>
{
    public async Task<UseCaseResult<Unit>> HandleAsync(RecordErrorCommand request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        // Todos os erros ficam registados; sem organização nem utilizador (ex.: login de um email sem conta) o erro é
        // anónimo e qualquer administrador o encontra pela referência.
        var userId = context.UserId ?? subject.UserId ?? request.ClaimedUserId;
        await writer.WriteAsync(
            new ErrorReportEntry(request.Reference, context.TenantId, userId, request.Status, request.Code, request.Message, subject.Note, request.Method, request.Path),
            cancellationToken);
        return UseCaseResult<Unit>.Success(Unit.Value);
    }
}
