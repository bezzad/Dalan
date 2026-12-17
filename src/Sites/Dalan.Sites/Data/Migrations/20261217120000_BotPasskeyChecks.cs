using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Sites.Data.Migrations
{
    /// <summary>
    /// SITE-64, SITE-65: a bot's passkey checks on the owner's console site: the hashes of the start token and of the one-time code
    /// back to Dalan. Only raw SQL reads them, so the model snapshot does not change.
    /// </summary>
    [DbContext(typeof(SitesDb))]
    [Migration("20261217120000_BotPasskeyChecks")]
    public partial class BotPasskeyChecks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE TABLE sites.bot_passkey_checks (
                    token_hash bytea NOT NULL,
                    owner_user_id bigint NOT NULL,
                    bot_id bigint NOT NULL,
                    site_name text NOT NULL,
                    return_path text NOT NULL,
                    fresh boolean NOT NULL,
                    created_at timestamp with time zone NOT NULL,
                    expires_at timestamp with time zone NOT NULL,
                    code_hash bytea NULL,
                    code_expires_at timestamp with time zone NULL,
                    used_at timestamp with time zone NULL,
                    CONSTRAINT pk_bot_passkey_checks PRIMARY KEY (token_hash),
                    CONSTRAINT ak_bot_passkey_checks_code_hash UNIQUE (code_hash)
                );
                CREATE INDEX ix_bot_passkey_checks_created_at ON sites.bot_passkey_checks (created_at);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE sites.bot_passkey_checks;");
        }
    }
}
