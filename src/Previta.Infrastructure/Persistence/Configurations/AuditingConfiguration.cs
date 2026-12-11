using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Previta.Domain.Common;

namespace Previta.Infrastructure.Persistence.Configurations;

internal static class AuditingConfiguration
{
    /// <summary>
    /// Colunas comuns aos agregados: datas e versão para concorrência optimista.
    /// </summary>
    public static void ConfigureAuditing<T>(this EntityTypeBuilder<T> builder)
        where T : AggregateRoot
    {
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();
        builder.Property(e => e.Version).IsRequired().IsConcurrencyToken();
        builder.Ignore(e => e.DomainEvents);
    }
}
