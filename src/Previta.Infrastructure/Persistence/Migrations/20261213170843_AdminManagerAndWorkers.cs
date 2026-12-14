using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previta.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdminManagerAndWorkers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Os papéis do Documento Mestre (TENANT_ADMIN, COMPANY_ADMIN, ...) e o papel de plataforma mantêm-se:
            // esta migration só acrescenta os trabalhadores e o limite de trabalhadores por empresa.
            migrationBuilder.AddColumn<int>(
                name: "active_workers",
                schema: "org",
                table: "companies",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "max_workers",
                schema: "org",
                table: "companies",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "workers",
                schema: "org",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    full_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    document_number = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    job_title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_workers", x => x.id);
                    table.ForeignKey(
                        name: "fk_workers_companies_tenant_id_company_id",
                        columns: x => new { x.tenant_id, x.company_id },
                        principalSchema: "org",
                        principalTable: "companies",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_companies_active_workers",
                schema: "org",
                table: "companies",
                sql: "active_workers >= 0 AND (max_workers IS NULL OR active_workers <= max_workers)");

            migrationBuilder.CreateIndex(
                name: "ix_workers_tenant_id_company_id_status",
                schema: "org",
                table: "workers",
                columns: new[] { "tenant_id", "company_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_workers_tenant_id_document_number",
                schema: "org",
                table: "workers",
                columns: new[] { "tenant_id", "document_number" },
                unique: true,
                filter: "document_number IS NOT NULL");

            migrationBuilder.Sql(Sql.AdminManagerWorkersSql.WorkersSecurityUp);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Sql.AdminManagerWorkersSql.WorkersSecurityDown);

            migrationBuilder.DropTable(
                name: "workers",
                schema: "org");

            migrationBuilder.DropCheckConstraint(
                name: "ck_companies_active_workers",
                schema: "org",
                table: "companies");

            migrationBuilder.DropColumn(
                name: "active_workers",
                schema: "org",
                table: "companies");

            migrationBuilder.DropColumn(
                name: "max_workers",
                schema: "org",
                table: "companies");
        }
    }
}
