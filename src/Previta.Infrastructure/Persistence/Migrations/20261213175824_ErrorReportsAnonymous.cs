using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previta.Infrastructure.Persistence.Migrations
{
    /// <summary>ADR-023: os erros anónimos (sem organização nem utilizador) ficam visíveis aos administradores.</summary>
    public partial class ErrorReportsAnonymous : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Sql.ErrorReportsSql.AnonymousUp);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Sql.ErrorReportsSql.AnonymousDown);
        }
    }
}
