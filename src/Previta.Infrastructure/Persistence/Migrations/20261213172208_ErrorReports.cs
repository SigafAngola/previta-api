using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previta.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ErrorReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ops");

            migrationBuilder.CreateTable(
                name: "error_reports",
                schema: "ops",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    method = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    path = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_error_reports", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_error_reports_reference",
                schema: "ops",
                table: "error_reports",
                column: "reference");

            migrationBuilder.CreateIndex(
                name: "ix_error_reports_tenant_id_occurred_at",
                schema: "ops",
                table: "error_reports",
                columns: new[] { "tenant_id", "occurred_at" });

            migrationBuilder.CreateIndex(
                name: "ix_error_reports_user_id_occurred_at",
                schema: "ops",
                table: "error_reports",
                columns: new[] { "user_id", "occurred_at" });

            migrationBuilder.Sql(Sql.ErrorReportsSql.Up);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Sql.ErrorReportsSql.Down);

            migrationBuilder.DropTable(
                name: "error_reports",
                schema: "ops");
        }
    }
}
