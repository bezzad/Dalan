using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Relay.Data.Migrations
{
    /// <summary>REL-43, ADM-39: the place of a listed bot. The listed ones keep their order by id. An older program ignores the column.</summary>
    [DbContext(typeof(RelayDb))]
    [Migration("20261225120000_ShowcaseOrder")]
    public partial class ShowcaseOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(name: "position", schema: "relay", table: "showcase", type: "integer", nullable: true);
            migrationBuilder.Sql("""
                UPDATE relay.showcase s SET position = o.place
                FROM (SELECT bot_id, row_number() OVER (ORDER BY bot_id) AS place FROM relay.showcase WHERE state = 1) o
                WHERE o.bot_id = s.bot_id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "position", schema: "relay", table: "showcase");
        }
    }
}
