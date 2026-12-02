using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Relay.Data.Migrations
{
    /// <summary>REL-65: the name of the builder's site a bot is linked to; null for none.</summary>
    [DbContext(typeof(RelayDb))]
    [Migration("20261202070000_BotSite")]
    public partial class BotSite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "site", schema: "relay", table: "bots", type: "text", nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "site", schema: "relay", table: "bots");
        }
    }
}
