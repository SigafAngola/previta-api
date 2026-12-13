using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previta.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PasswordReset : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "password_reset_challenges",
                schema: "identity",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code_hash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: false),
                    issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    code_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    failed_attempts = table.Column<int>(type: "integer", nullable: false),
                    verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reset_token_hash = table.Column<byte[]>(type: "bytea", maxLength: 32, nullable: true),
                    reset_token_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    invalidated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_password_reset_challenges", x => x.id);
                    table.ForeignKey(
                        name: "fk_password_reset_challenges_users_user_id",
                        column: x => x.user_id,
                        principalSchema: "identity",
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_password_reset_challenges_reset_token_hash",
                schema: "identity",
                table: "password_reset_challenges",
                column: "reset_token_hash",
                unique: true,
                filter: "reset_token_hash IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_password_reset_challenges_user_id_issued_at",
                schema: "identity",
                table: "password_reset_challenges",
                columns: new[] { "user_id", "issued_at" });

            // A aplicação (previta_app) lê, cria e actualiza pedidos; nunca apaga (ADR-022).
            migrationBuilder.Sql("GRANT SELECT, INSERT, UPDATE ON identity.password_reset_challenges TO previta_app;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("REVOKE ALL ON identity.password_reset_challenges FROM previta_app;");

            migrationBuilder.DropTable(
                name: "password_reset_challenges",
                schema: "identity");
        }
    }
}
