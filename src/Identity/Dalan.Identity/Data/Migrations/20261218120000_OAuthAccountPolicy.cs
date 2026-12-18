using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Identity.Data.Migrations
{
    /// <summary>
    /// AUTH-57: the account policy of each Login with Dalan client. Every existing row gets the default
    /// <c>ANY_DALAN_ACCOUNT</c>, its behavior before the rule; the check constraint keeps any other text out. Down drops the
    /// column, and the server before this change never read it, so a rollback is the old binary plus Down. Only raw SQL reads
    /// it, so the model snapshot does not change.
    /// </summary>
    [DbContext(typeof(IdentityDb))]
    [Migration("20261218120000_OAuthAccountPolicy")]
    public partial class OAuthAccountPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE identity.oauth_clients
                    ADD COLUMN account_policy text NOT NULL DEFAULT 'ANY_DALAN_ACCOUNT',
                    ADD CONSTRAINT ck_oauth_clients_account_policy CHECK (account_policy IN
                        ('ANY_DALAN_ACCOUNT', 'VERIFIED_EMAIL', 'VERIFIED_PHONE', 'VERIFIED_EMAIL_OR_PHONE', 'VERIFIED_EMAIL_AND_PHONE'));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE identity.oauth_clients DROP CONSTRAINT ck_oauth_clients_account_policy, DROP COLUMN account_policy;
                """);
        }
    }
}
