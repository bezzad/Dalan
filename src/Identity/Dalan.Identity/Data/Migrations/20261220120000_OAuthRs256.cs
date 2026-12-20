using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Identity.Data.Migrations
{
    /// <summary>
    /// AUTH-73: RS256 ID tokens. Every key row says its algorithm (the rows so far are ES256). Every client says how its ID
    /// tokens are signed: the clients so far keep ES256 (their apps check ES256), a new one gets RS256, the default of OpenID
    /// Connect. Nothing is dropped. Only raw SQL reads these, so the model snapshot does not change. A rollback is the old binary
    /// plus Down, which first deletes the RSA keys (the old binary would read them as EC keys).
    /// </summary>
    [DbContext(typeof(IdentityDb))]
    [Migration("20261220120000_OAuthRs256")]
    public partial class OAuthRs256 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE identity.oauth_keys
                    ADD COLUMN alg text NOT NULL DEFAULT 'ES256',
                    ADD CONSTRAINT ck_oauth_keys_alg CHECK (alg IN ('ES256', 'RS256'));
                ALTER TABLE identity.oauth_clients
                    ADD COLUMN id_token_alg text NOT NULL DEFAULT 'ES256',
                    ADD CONSTRAINT ck_oauth_clients_id_token_alg CHECK (id_token_alg IN ('ES256', 'RS256'));
                ALTER TABLE identity.oauth_clients ALTER COLUMN id_token_alg SET DEFAULT 'RS256';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM identity.oauth_keys WHERE alg = 'RS256';
                ALTER TABLE identity.oauth_clients DROP CONSTRAINT ck_oauth_clients_id_token_alg, DROP COLUMN id_token_alg;
                ALTER TABLE identity.oauth_keys DROP CONSTRAINT ck_oauth_keys_alg, DROP COLUMN alg;
                """);
        }
    }
}
