using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previta.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class BillingProofExceptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_licenses_proof_length",
                schema: "billing",
                table: "licenses");

            migrationBuilder.AddColumn<bool>(
                name: "has_proof",
                schema: "billing",
                table: "licenses",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "proof_exception_reason",
                schema: "billing",
                table: "licenses",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_licenses_proof_exception_reason",
                schema: "billing",
                table: "licenses",
                sql: "(has_proof AND proof_exception_reason IS NULL) OR (NOT has_proof AND proof_exception_reason IS NOT NULL AND length(proof_exception_reason) BETWEEN 10 AND 500)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_licenses_proof_length",
                schema: "billing",
                table: "licenses",
                sql: "(has_proof AND proof_length > 0 AND proof_length <= 10485760) OR (NOT has_proof AND proof_length = 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_licenses_proof_exception_reason",
                schema: "billing",
                table: "licenses");

            migrationBuilder.DropCheckConstraint(
                name: "ck_licenses_proof_length",
                schema: "billing",
                table: "licenses");

            migrationBuilder.DropColumn(
                name: "has_proof",
                schema: "billing",
                table: "licenses");

            migrationBuilder.DropColumn(
                name: "proof_exception_reason",
                schema: "billing",
                table: "licenses");

            migrationBuilder.AddCheckConstraint(
                name: "ck_licenses_proof_length",
                schema: "billing",
                table: "licenses",
                sql: "proof_length > 0 AND proof_length <= 10485760");
        }
    }
}
