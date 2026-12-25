using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Relay.Data.Migrations
{
    /// <summary>ADM-42, REL-73: the admin's pictures of a listed bot. An older program ignores the table.</summary>
    [DbContext(typeof(RelayDb))]
    [Migration("20261225180000_ShowcasePictures")]
    public partial class ShowcasePictures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "showcase_pictures",
                schema: "relay",
                columns: table => new
                {
                    bot_id = table.Column<long>(type: "bigint", nullable: false),
                    both = table.Column<byte[]>(type: "bytea", nullable: true),
                    both_type = table.Column<string>(type: "text", nullable: true),
                    fa = table.Column<byte[]>(type: "bytea", nullable: true),
                    fa_type = table.Column<string>(type: "text", nullable: true),
                    en = table.Column<byte[]>(type: "bytea", nullable: true),
                    en_type = table.Column<string>(type: "text", nullable: true),
                    alt_fa = table.Column<string>(type: "text", nullable: false),
                    alt_en = table.Column<string>(type: "text", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_showcase_pictures", x => x.bot_id);
                    table.ForeignKey(
                        name: "fk_showcase_pictures_showcase_bot_id",
                        column: x => x.bot_id,
                        principalSchema: "relay",
                        principalTable: "showcase",
                        principalColumn: "bot_id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "showcase_pictures", schema: "relay");
        }
    }
}
