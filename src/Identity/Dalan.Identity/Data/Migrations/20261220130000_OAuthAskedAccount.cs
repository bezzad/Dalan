using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Identity.Data.Migrations
{
    /// <summary>
    /// AUTH-75: the account requirement an app asked for at authorize (<c>dalan_account</c>) stays with the code, the access token
    /// and the refresh token, so the token step, refresh and the policy claim use it. Null: the app asked for nothing more than
    /// its client's policy. New nullable columns only; the old binary never read them, so a rollback is the old binary plus Down.
    /// </summary>
    [DbContext(typeof(IdentityDb))]
    [Migration("20261220130000_OAuthAskedAccount")]
    public partial class OAuthAskedAccount : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE identity.oauth_codes ADD COLUMN asked_account text;
                ALTER TABLE identity.oauth_tokens ADD COLUMN asked_account text;
                ALTER TABLE identity.oauth_refresh_tokens ADD COLUMN asked_account text;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE identity.oauth_refresh_tokens DROP COLUMN asked_account;
                ALTER TABLE identity.oauth_tokens DROP COLUMN asked_account;
                ALTER TABLE identity.oauth_codes DROP COLUMN asked_account;
                """);
        }
    }
}
