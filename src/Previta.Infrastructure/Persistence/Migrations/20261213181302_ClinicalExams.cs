using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previta.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ClinicalExams : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "clinical");

            migrationBuilder.AddUniqueConstraint(
                name: "ak_workers_tenant_id_id",
                schema: "org",
                table: "workers",
                columns: new[] { "tenant_id", "id" });

            migrationBuilder.CreateTable(
                name: "exam_types",
                schema: "clinical",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_types", x => x.id);
                    table.UniqueConstraint("ak_exam_types_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_exam_types_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "platform",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exams",
                schema: "clinical",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_id = table.Column<Guid>(type: "uuid", nullable: false),
                    worker_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    requested_by = table.Column<Guid>(type: "uuid", nullable: false),
                    scheduled_for = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    clinical_notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    aptitude = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    restrictions = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    recommendations = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    valid_until = table.Column<DateOnly>(type: "date", nullable: true),
                    examined_by = table.Column<Guid>(type: "uuid", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    cancellation_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    activity_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exams", x => x.id);
                    table.ForeignKey(
                        name: "fk_exams_companies_tenant_id_company_id",
                        columns: x => new { x.tenant_id, x.company_id },
                        principalSchema: "org",
                        principalTable: "companies",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_exams_workers_tenant_id_worker_id",
                        columns: x => new { x.tenant_id, x.worker_id },
                        principalSchema: "org",
                        principalTable: "workers",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exam_items",
                schema: "clinical",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    exam_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    outcome = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    result = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    performed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    recorded_by = table.Column<Guid>(type: "uuid", nullable: true),
                    exam_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exam_items", x => x.id);
                    table.ForeignKey(
                        name: "fk_exam_items_exam_types_tenant_id_exam_type_id",
                        columns: x => new { x.tenant_id, x.exam_type_id },
                        principalSchema: "clinical",
                        principalTable: "exam_types",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_exam_items_exams_exam_id",
                        column: x => x.exam_id,
                        principalSchema: "clinical",
                        principalTable: "exams",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exam_items_exam_id",
                schema: "clinical",
                table: "exam_items",
                column: "exam_id");

            migrationBuilder.CreateIndex(
                name: "ix_exam_items_tenant_id_exam_type_id",
                schema: "clinical",
                table: "exam_items",
                columns: new[] { "tenant_id", "exam_type_id" });

            migrationBuilder.CreateIndex(
                name: "ix_exam_types_tenant_id_status",
                schema: "clinical",
                table: "exam_types",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_exams_tenant_id_company_id",
                schema: "clinical",
                table: "exams",
                columns: new[] { "tenant_id", "company_id" });

            migrationBuilder.CreateIndex(
                name: "ix_exams_tenant_id_status_scheduled_for",
                schema: "clinical",
                table: "exams",
                columns: new[] { "tenant_id", "status", "scheduled_for" });

            migrationBuilder.CreateIndex(
                name: "ix_exams_tenant_id_worker_id_completed_at",
                schema: "clinical",
                table: "exams",
                columns: new[] { "tenant_id", "worker_id", "completed_at" });

            migrationBuilder.Sql(Sql.ClinicalSql.Up);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Sql.ClinicalSql.Down);

            migrationBuilder.DropTable(
                name: "exam_items",
                schema: "clinical");

            migrationBuilder.DropTable(
                name: "exam_types",
                schema: "clinical");

            migrationBuilder.DropTable(
                name: "exams",
                schema: "clinical");

            migrationBuilder.DropUniqueConstraint(
                name: "ak_workers_tenant_id_id",
                schema: "org",
                table: "workers");
        }
    }
}
