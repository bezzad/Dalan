using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Identity.Data.Migrations
{
    /// <summary>
    /// AUTH-56: Login with Dalan apps that are not Dalan sites live in the same table as site clients, so every code, token,
    /// consent and policy (AUTH-57, AUTH-58) works the same. Every existing row becomes a confidential site client with no
    /// registered addresses and every scope (null): exactly how it worked before. A public app keeps an empty secret hash,
    /// which no secret ever matches. Only raw SQL reads these, so the model snapshot does not change; the server before this
    /// change never read them, so a rollback is the old binary plus Down (which drops the apps first).
    /// </summary>
    [DbContext(typeof(IdentityDb))]
    [Migration("20261219120000_OAuthApps")]
    public partial class OAuthApps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE identity.oauth_clients
                    ADD COLUMN kind text NOT NULL DEFAULT 'site',
                    ADD COLUMN client_type text NOT NULL DEFAULT 'confidential',
                    ADD COLUMN name text,
                    ADD COLUMN description text,
                    ADD COLUMN redirect_uris text[] NOT NULL DEFAULT '{}',
                    ADD COLUMN post_logout_redirect_uris text[] NOT NULL DEFAULT '{}',
                    ADD COLUMN allowed_scopes text[],
                    ADD COLUMN logo bytea,
                    ADD COLUMN logo_type text,
                    ADD CONSTRAINT ck_oauth_clients_kind CHECK (kind IN ('site', 'app')),
                    ADD CONSTRAINT ck_oauth_clients_client_type CHECK (client_type IN ('confidential', 'public')),
                    ADD CONSTRAINT ck_oauth_clients_site_confidential CHECK (kind = 'app' OR client_type = 'confidential');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM identity.oauth_consents WHERE client_id IN (SELECT client_id FROM identity.oauth_clients WHERE kind = 'app');
                DELETE FROM identity.oauth_codes WHERE client_id IN (SELECT client_id FROM identity.oauth_clients WHERE kind = 'app');
                DELETE FROM identity.oauth_tokens WHERE client_id IN (SELECT client_id FROM identity.oauth_clients WHERE kind = 'app');
                DELETE FROM identity.oauth_refresh_tokens WHERE client_id IN (SELECT client_id FROM identity.oauth_clients WHERE kind = 'app');
                DELETE FROM identity.oauth_clients WHERE kind = 'app';
                ALTER TABLE identity.oauth_clients
                    DROP CONSTRAINT ck_oauth_clients_site_confidential, DROP CONSTRAINT ck_oauth_clients_client_type,
                    DROP CONSTRAINT ck_oauth_clients_kind, DROP COLUMN logo_type, DROP COLUMN logo, DROP COLUMN allowed_scopes,
                    DROP COLUMN post_logout_redirect_uris, DROP COLUMN redirect_uris, DROP COLUMN description, DROP COLUMN name,
                    DROP COLUMN client_type, DROP COLUMN kind;
                """);
        }
    }
}
