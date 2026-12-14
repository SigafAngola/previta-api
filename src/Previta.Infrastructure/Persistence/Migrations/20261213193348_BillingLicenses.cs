using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previta.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BillingLicenses : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "billing");

            migrationBuilder.CreateTable(
                name: "licenses",
                schema: "billing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target_id = table.Column<Guid>(type: "uuid", nullable: false),
                    target = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    proof_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    proof_length = table.Column<long>(type: "bigint", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    valid_from = table.Column<DateOnly>(type: "date", nullable: true),
                    valid_until = table.Column<DateOnly>(type: "date", nullable: true),
                    reviewed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    rejection_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_licenses", x => x.id);
                    table.CheckConstraint("ck_licenses_proof_length", "proof_length > 0 AND proof_length <= 10485760");
                    table.CheckConstraint("ck_licenses_validity", "valid_from IS NULL OR valid_until IS NULL OR valid_until >= valid_from");
                    table.ForeignKey(
                        name: "fk_licenses_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalSchema: "platform",
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.Sql("""
                GRANT USAGE ON SCHEMA billing TO previta_app;
                GRANT SELECT, INSERT, UPDATE ON billing.licenses TO previta_app;
                ALTER TABLE billing.licenses ENABLE ROW LEVEL SECURITY;
                ALTER TABLE billing.licenses FORCE ROW LEVEL SECURITY;
                CREATE POLICY tenant_isolation ON billing.licenses
                    USING (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid)
                    WITH CHECK (tenant_id = NULLIF(current_setting('app.tenant_id', true), '')::uuid);
                """);

            migrationBuilder.Sql("""
                UPDATE platform.tenants
                SET status = 'Suspended', version = version + 1, updated_at = now()
                WHERE status = 'Active'
                  AND NOT EXISTS (
                      SELECT 1 FROM billing.licenses l
                      WHERE l.tenant_id = platform.tenants.id
                        AND l.target = 'Organization'
                        AND l.target_id = platform.tenants.id
                        AND l.status = 'Active'
                        AND l.valid_from <= CURRENT_DATE
                        AND l.valid_until >= CURRENT_DATE
                  );

                UPDATE org.companies
                SET status = 'Inactive', version = version + 1, updated_at = now()
                WHERE status = 'Active'
                  AND NOT EXISTS (
                      SELECT 1 FROM billing.licenses l
                      WHERE l.tenant_id = org.companies.tenant_id
                        AND l.target = 'Company'
                        AND l.target_id = org.companies.id
                        AND l.status = 'Active'
                        AND l.valid_from <= CURRENT_DATE
                        AND l.valid_until >= CURRENT_DATE
                  );
                """);

            migrationBuilder.CreateIndex(
                name: "ix_licenses_status_valid_until",
                schema: "billing",
                table: "licenses",
                columns: new[] { "status", "valid_until" });

            migrationBuilder.CreateIndex(
                name: "ix_licenses_tenant_id_target_target_id",
                schema: "billing",
                table: "licenses",
                columns: new[] { "tenant_id", "target", "target_id" },
                unique: true,
                filter: "\"status\" = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY IF EXISTS tenant_isolation ON billing.licenses;
                REVOKE ALL ON billing.licenses FROM previta_app;
                REVOKE USAGE ON SCHEMA billing FROM previta_app;
                """);

            migrationBuilder.DropTable(
                name: "licenses",
                schema: "billing");
        }
    }
}
