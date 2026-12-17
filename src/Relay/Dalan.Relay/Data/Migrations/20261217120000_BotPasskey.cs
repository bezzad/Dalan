using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Relay.Data.Migrations
{
    /// <summary>
    /// REL-69: Login with Passkey of a bot, off (false) for every bot so far, so no bot changes. REL-71: the hashes of its recovery
    /// codes, read only by raw SQL, so that table is not in the model.
    /// </summary>
    [DbContext(typeof(RelayDb))]
    [Migration("20261217120000_BotPasskey")]
    public partial class BotPasskey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(name: "passkey", schema: "relay", table: "bots", type: "boolean", nullable: false, defaultValue: false);
            migrationBuilder.Sql("""
                CREATE TABLE relay.bot_recovery_codes (
                    bot_id bigint NOT NULL REFERENCES relay.bots (id) ON DELETE CASCADE,
                    code_hash bytea NOT NULL,
                    CONSTRAINT pk_bot_recovery_codes PRIMARY KEY (bot_id, code_hash)
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE relay.bot_recovery_codes;");
            migrationBuilder.DropColumn(name: "passkey", schema: "relay", table: "bots");
        }
    }
}
