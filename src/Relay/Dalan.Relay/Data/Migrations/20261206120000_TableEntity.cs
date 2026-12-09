using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Relay.Data.Migrations
{
    /// <summary>REL-68: a table entity keeps its cells in the new field Table of the jsonb content; no column changes.</summary>
    [DbContext(typeof(RelayDb))]
    [Migration("20261206120000_TableEntity")]
    public partial class TableEntity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
