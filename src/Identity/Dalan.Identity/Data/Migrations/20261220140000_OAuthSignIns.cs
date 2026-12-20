using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Dalan.Identity.Data.Migrations;

/// <summary>AUTH-76: bounded diagnostic history, deleted with the client. Only raw SQL uses it.</summary>
[DbContext(typeof(IdentityDb))]
[Migration("20261220140000_OAuthSignIns")]
public partial class OAuthSignIns : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE identity.oauth_clients ADD COLUMN sign_ins text[] NOT NULL DEFAULT '{}';");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE identity.oauth_clients DROP COLUMN sign_ins;");
}
