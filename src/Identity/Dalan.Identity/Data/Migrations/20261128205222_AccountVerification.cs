using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Identity.Data.Migrations
{
    /// <inheritdoc />
    public partial class AccountVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "email_verified_at",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "first_name",
                schema: "identity",
                table: "users",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "last_name",
                schema: "identity",
                table: "users",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "national_id",
                schema: "identity",
                table: "users",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "national_id_check",
                schema: "identity",
                table: "users",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "national_id_checked_at",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "phone_verified_at",
                schema: "identity",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "unverified_email",
                schema: "identity",
                table: "users",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "unverified_phone",
                schema: "identity",
                table: "users",
                type: "text",
                nullable: true);

            // AUTH-48: phones and emails from before this change were proven by a code or by GitHub.
            // AUTH-39: bots need no phone, so with Identity:AutoBuilder (start on) every user not refused is a builder.
            // AUTH-49: one row per email link; only the hash of its token is kept.
            migrationBuilder.Sql("""
                UPDATE identity.users SET phone_verified_at = created_at WHERE phone IS NOT NULL;
                UPDATE identity.users SET email_verified_at = created_at WHERE email IS NOT NULL;
                UPDATE identity.users SET builder = 2 WHERE builder IN (0, 1);
                CREATE TABLE identity.email_links (
                    token_hash bytea NOT NULL,
                    user_id bigint NOT NULL REFERENCES identity.users (id) ON DELETE CASCADE,
                    email text NOT NULL,
                    sent_at timestamp with time zone NOT NULL,
                    expires_at timestamp with time zone NOT NULL,
                    used_at timestamp with time zone,
                    CONSTRAINT pk_email_links PRIMARY KEY (token_hash)
                );
                CREATE INDEX ix_email_links_user_id ON identity.email_links (user_id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE identity.email_links;");
            migrationBuilder.DropColumn(
                name: "email_verified_at",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "first_name",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "last_name",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "national_id",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "national_id_check",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "national_id_checked_at",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "phone_verified_at",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "unverified_email",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "unverified_phone",
                schema: "identity",
                table: "users");
        }
    }
}
