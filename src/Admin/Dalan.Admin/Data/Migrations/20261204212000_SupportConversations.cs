using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Dalan.Admin.Data.Migrations
{
    /// <inheritdoc />
    public partial class SupportConversations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "awaiting_guest_proof",
                schema: "admin",
                table: "contact_messages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "guest_verified_at",
                schema: "admin",
                table: "contact_messages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "owner_unread",
                schema: "admin",
                table: "contact_messages",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "resolved_at",
                schema: "admin",
                table: "contact_messages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "subject",
                schema: "admin",
                table: "contact_messages",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                schema: "admin",
                table: "contact_messages",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "support_replies",
                schema: "admin",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    conversation_id = table.Column<long>(type: "bigint", nullable: false),
                    text = table.Column<string>(type: "text", nullable: false),
                    at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    admin_id = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_support_replies", x => x.id);
                    table.ForeignKey(
                        name: "fk_support_replies_contact_messages_conversation_id",
                        column: x => x.conversation_id,
                        principalSchema: "admin",
                        principalTable: "contact_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_contact_messages_email",
                schema: "admin",
                table: "contact_messages",
                column: "email",
                filter: "user_id IS NULL AND guest_verified_at IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_contact_messages_user_id_id",
                schema: "admin",
                table: "contact_messages",
                columns: new[] { "user_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_support_replies_conversation_id_id",
                schema: "admin",
                table: "support_replies",
                columns: new[] { "conversation_id", "id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "support_replies",
                schema: "admin");

            migrationBuilder.DropIndex(
                name: "ix_contact_messages_email",
                schema: "admin",
                table: "contact_messages");

            migrationBuilder.DropIndex(
                name: "ix_contact_messages_user_id_id",
                schema: "admin",
                table: "contact_messages");

            migrationBuilder.DropColumn(
                name: "awaiting_guest_proof",
                schema: "admin",
                table: "contact_messages");

            migrationBuilder.DropColumn(
                name: "guest_verified_at",
                schema: "admin",
                table: "contact_messages");

            migrationBuilder.DropColumn(
                name: "owner_unread",
                schema: "admin",
                table: "contact_messages");

            migrationBuilder.DropColumn(
                name: "resolved_at",
                schema: "admin",
                table: "contact_messages");

            migrationBuilder.DropColumn(
                name: "subject",
                schema: "admin",
                table: "contact_messages");

            migrationBuilder.DropColumn(
                name: "updated_at",
                schema: "admin",
                table: "contact_messages");
        }
    }
}
