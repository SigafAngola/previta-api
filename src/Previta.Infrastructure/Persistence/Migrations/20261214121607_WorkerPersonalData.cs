using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previta.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class WorkerPersonalData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "address",
                schema: "org",
                table: "workers",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "birth_date",
                schema: "org",
                table: "workers",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "email",
                schema: "org",
                table: "workers",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "employee_number",
                schema: "org",
                table: "workers",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "gender",
                schema: "org",
                table: "workers",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "phone",
                schema: "org",
                table: "workers",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_workers_tenant_id_company_id_employee_number",
                schema: "org",
                table: "workers",
                columns: new[] { "tenant_id", "company_id", "employee_number" },
                unique: true,
                filter: "employee_number IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_workers_tenant_id_company_id_employee_number",
                schema: "org",
                table: "workers");

            migrationBuilder.DropColumn(
                name: "address",
                schema: "org",
                table: "workers");

            migrationBuilder.DropColumn(
                name: "birth_date",
                schema: "org",
                table: "workers");

            migrationBuilder.DropColumn(
                name: "email",
                schema: "org",
                table: "workers");

            migrationBuilder.DropColumn(
                name: "employee_number",
                schema: "org",
                table: "workers");

            migrationBuilder.DropColumn(
                name: "gender",
                schema: "org",
                table: "workers");

            migrationBuilder.DropColumn(
                name: "phone",
                schema: "org",
                table: "workers");
        }
    }
}
