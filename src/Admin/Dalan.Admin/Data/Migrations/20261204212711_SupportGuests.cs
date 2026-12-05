using System;
using System.Net;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Dalan.Admin.Data.Migrations
{
    /// <inheritdoc />
    public partial class SupportGuests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "support_challenges",
                schema: "admin",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    address = table.Column<IPAddress>(type: "inet", nullable: false),
                    protected_answer = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_support_challenges", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "support_guest_links",
                schema: "admin",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    conversation_id = table.Column<long>(type: "bigint", nullable: false),
                    email = table.Column<string>(type: "text", nullable: false),
                    token_hash = table.Column<string>(type: "text", nullable: false),
                    protected_token = table.Column<string>(type: "text", nullable: true),
                    address = table.Column<IPAddress>(type: "inet", nullable: true),
                    port = table.Column<int>(type: "integer", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_support_guest_links", x => x.id);
                    table.ForeignKey(
                        name: "fk_support_guest_links_contact_messages_conversation_id",
                        column: x => x.conversation_id,
                        principalSchema: "admin",
                        principalTable: "contact_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_support_challenges_address_created_at",
                schema: "admin",
                table: "support_challenges",
                columns: new[] { "address", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_support_challenges_created_at",
                schema: "admin",
                table: "support_challenges",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_support_guest_links_address_created_at",
                schema: "admin",
                table: "support_guest_links",
                columns: new[] { "address", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_support_guest_links_conversation_id",
                schema: "admin",
                table: "support_guest_links",
                column: "conversation_id");

            migrationBuilder.CreateIndex(
                name: "ix_support_guest_links_email_created_at",
                schema: "admin",
                table: "support_guest_links",
                columns: new[] { "email", "created_at" });

            migrationBuilder.CreateIndex(
                name: "ix_support_guest_links_next_attempt_at",
                schema: "admin",
                table: "support_guest_links",
                column: "next_attempt_at",
                filter: "protected_token IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_support_guest_links_token_hash",
                schema: "admin",
                table: "support_guest_links",
                column: "token_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "support_challenges",
                schema: "admin");

            migrationBuilder.DropTable(
                name: "support_guest_links",
                schema: "admin");
        }
    }
}
