using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Identity.Data.Migrations
{
    /// <summary>
    /// AUTH-65: the ID token signing keys. The root key (from the configuration or the key file) gets a row with no private part
    /// at the first start, so it keeps signing as before; a rotated key is kept sealed with a key derived from the root. Only raw
    /// SQL reads it, so the model snapshot does not change; the server before this change never read it, so a rollback is the old
    /// binary plus Down (the old binary signs with the root key, which was never changed).
    /// </summary>
    [DbContext(typeof(IdentityDb))]
    [Migration("20261218150000_OAuthKeys")]
    public partial class OAuthKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE identity.oauth_keys (
                    kid text NOT NULL,
                    private_key bytea,
                    created_at timestamp with time zone NOT NULL,
                    active_from timestamp with time zone NOT NULL,
                    CONSTRAINT pk_oauth_keys PRIMARY KEY (kid)
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE identity.oauth_keys;");
        }
    }
}
