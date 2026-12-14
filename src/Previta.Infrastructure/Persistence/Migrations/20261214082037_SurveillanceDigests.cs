using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Previta.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SurveillanceDigests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "surveillance_digests",
                schema: "clinical",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    week_start = table.Column<DateOnly>(type: "date", nullable: false),
                    sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expired = table.Column<int>(type: "integer", nullable: false),
                    expiring = table.Column<int>(type: "integer", nullable: false),
                    never_examined = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_surveillance_digests", x => new { x.tenant_id, x.user_id, x.week_start });
                });

            migrationBuilder.Sql(Sql.SurveillanceDigestsSql.Up);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Sql.SurveillanceDigestsSql.Down);

            migrationBuilder.DropTable(
                name: "surveillance_digests",
                schema: "clinical");
        }
    }
}
