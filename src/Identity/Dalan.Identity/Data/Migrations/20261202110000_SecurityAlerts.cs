using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Identity.Data.Migrations
{
    /// <summary>
    /// NTF-16: the revoke links of security alerts (only the hash of the token). NTF-17: the browsers each user logged in
    /// from (only the hash of the device cookie). Only raw SQL reads them, so the model snapshot does not change.
    /// </summary>
    [DbContext(typeof(IdentityDb))]
    [Migration("20261202110000_SecurityAlerts")]
    public partial class SecurityAlerts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE identity.revoke_links (
                    token_hash bytea NOT NULL,
                    user_id bigint NOT NULL REFERENCES identity.users (id) ON DELETE CASCADE,
                    expires_at timestamp with time zone NOT NULL,
                    used_at timestamp with time zone,
                    CONSTRAINT pk_revoke_links PRIMARY KEY (token_hash)
                );
                CREATE INDEX ix_revoke_links_user_id ON identity.revoke_links (user_id);
                CREATE TABLE identity.known_devices (
                    user_id bigint NOT NULL REFERENCES identity.users (id) ON DELETE CASCADE,
                    device_hash bytea NOT NULL,
                    seen_at timestamp with time zone NOT NULL,
                    CONSTRAINT pk_known_devices PRIMARY KEY (user_id, device_hash)
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE identity.known_devices; DROP TABLE identity.revoke_links;");
        }
    }
}
