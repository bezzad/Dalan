using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Dalan.Admin.Data.Migrations
{
    /// <inheritdoc />
    public partial class SupportDeliveries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "request_id",
                schema: "admin",
                table: "support_replies",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "support_jobs",
                schema: "admin",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    conversation_id = table.Column<long>(type: "bigint", nullable: false),
                    reply_id = table.Column<long>(type: "bigint", nullable: true),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    guest_link = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_support_jobs", x => x.id);
                    table.ForeignKey(
                        name: "fk_support_jobs_contact_messages_conversation_id",
                        column: x => x.conversation_id,
                        principalSchema: "admin",
                        principalTable: "contact_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_support_replies_conversation_id_admin_id_request_id",
                schema: "admin",
                table: "support_replies",
                columns: new[] { "conversation_id", "admin_id", "request_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_support_jobs_conversation_id",
                schema: "admin",
                table: "support_jobs",
                column: "conversation_id");

            migrationBuilder.CreateIndex(
                name: "ix_support_jobs_next_attempt_at",
                schema: "admin",
                table: "support_jobs",
                column: "next_attempt_at");

            migrationBuilder.CreateIndex(
                name: "ix_support_jobs_reply_id",
                schema: "admin",
                table: "support_jobs",
                column: "reply_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "support_jobs",
                schema: "admin");

            migrationBuilder.DropIndex(
                name: "ix_support_replies_conversation_id_admin_id_request_id",
                schema: "admin",
                table: "support_replies");

            migrationBuilder.DropColumn(
                name: "request_id",
                schema: "admin",
                table: "support_replies");
        }
    }
}
