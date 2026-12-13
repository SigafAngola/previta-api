using Microsoft.EntityFrameworkCore;
using Npgsql;
using Previta.Application.Common;

namespace Previta.Infrastructure.Persistence;

internal sealed class UnitOfWork(PrevitaDbContext db) : IUnitOfWork
{
    public async Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }
}
