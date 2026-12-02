using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Relay.Data.Migrations
{
    /// <summary>REL-64: a bot is public (false, every bot so far) or private.</summary>
    [DbContext(typeof(RelayDb))]
    [Migration("20261202060000_PrivateBots")]
    public partial class PrivateBots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(name: "private", schema: "relay", table: "bots", type: "boolean", nullable: false, defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "private", schema: "relay", table: "bots");
        }
    }
}
