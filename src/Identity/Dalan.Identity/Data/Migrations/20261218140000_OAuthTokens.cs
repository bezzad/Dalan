using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Identity.Data.Migrations
{
    /// <summary>
    /// AUTH-61: a client's switch "may ask for the phone" (off for every existing row, so nothing new goes out), the user's
    /// phone tick on the consent, the code and the access token (off). AUTH-70: the access token keeps the method policy its
    /// login met, for the policy claim of userinfo. AUTH-62: the refresh tokens (hashes); a family is every token of one code
    /// (<c>code_hash</c>), so a replay or a reused code ends all of them. AUTH-63: indexes to end a user's or a client's tokens
    /// at once. Only raw SQL reads these, so the model snapshot does not change; the server before this change never read
    /// them, so a rollback is the old binary plus Down.
    /// </summary>
    [DbContext(typeof(IdentityDb))]
    [Migration("20261218140000_OAuthTokens")]
    public partial class OAuthTokens : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE identity.oauth_clients ADD COLUMN phone_allowed boolean NOT NULL DEFAULT false;
                ALTER TABLE identity.oauth_consents ADD COLUMN phone boolean NOT NULL DEFAULT false;
                ALTER TABLE identity.oauth_codes ADD COLUMN phone boolean NOT NULL DEFAULT false;
                ALTER TABLE identity.oauth_tokens ADD COLUMN phone boolean NOT NULL DEFAULT false, ADD COLUMN acr text;
                CREATE INDEX ix_oauth_tokens_user_id_client_id ON identity.oauth_tokens (user_id, client_id);
                CREATE INDEX ix_oauth_tokens_client_id ON identity.oauth_tokens (client_id);

                CREATE TABLE identity.oauth_refresh_tokens (
                    token_hash bytea NOT NULL,
                    code_hash bytea NOT NULL,
                    client_id text NOT NULL,
                    user_id bigint NOT NULL REFERENCES identity.users (id) ON DELETE CASCADE,
                    scopes text NOT NULL,
                    email boolean NOT NULL,
                    phone boolean NOT NULL,
                    auth_time timestamp with time zone,
                    amr text,
                    acr text,
                    created_at timestamp with time zone NOT NULL,
                    expires_at timestamp with time zone NOT NULL,
                    used_at timestamp with time zone,
                    CONSTRAINT pk_oauth_refresh_tokens PRIMARY KEY (token_hash)
                );
                CREATE INDEX ix_oauth_refresh_tokens_code_hash ON identity.oauth_refresh_tokens (code_hash);
                CREATE INDEX ix_oauth_refresh_tokens_user_id_client_id ON identity.oauth_refresh_tokens (user_id, client_id);
                CREATE INDEX ix_oauth_refresh_tokens_client_id ON identity.oauth_refresh_tokens (client_id);
                CREATE INDEX ix_oauth_refresh_tokens_expires_at ON identity.oauth_refresh_tokens (expires_at);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TABLE identity.oauth_refresh_tokens;
                DROP INDEX identity.ix_oauth_tokens_client_id;
                DROP INDEX identity.ix_oauth_tokens_user_id_client_id;
                ALTER TABLE identity.oauth_tokens DROP COLUMN acr, DROP COLUMN phone;
                ALTER TABLE identity.oauth_codes DROP COLUMN phone;
                ALTER TABLE identity.oauth_consents DROP COLUMN phone;
                ALTER TABLE identity.oauth_clients DROP COLUMN phone_allowed;
                """);
        }
    }
}
