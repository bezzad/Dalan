using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Dalan.Relay.Data.Migrations;

/// <summary>REL-77, REL-81. No existing message is rewritten. Old binaries can still insert bots.</summary>
[DbContext(typeof(RelayDb))]
[Migration("20261230140000_ButtonIcons")]
public partial class ButtonIcons : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "button_icons_version", schema: "relay", table: "bots", type: "integer", nullable: false, defaultValue: 0);
        migrationBuilder.Sql("""
            CREATE TABLE relay.button_icons (
                bot_id bigint NOT NULL REFERENCES relay.bots (id) ON DELETE CASCADE,
                name text NOT NULL,
                key text NOT NULL UNIQUE,
                tint boolean NOT NULL,
                image bytea NOT NULL,
                updated_at timestamptz NOT NULL,
                PRIMARY KEY (bot_id, name)
            );
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "button_icons", schema: "relay");
        migrationBuilder.DropColumn(name: "button_icons_version", schema: "relay", table: "bots");
    }
}
