using System;
using System.IO;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Dalan.Admin.Data.Migrations
{
    /// <summary>
    /// ADM-36: the sites and games of the showcase, and the three entries that were a file of the client, with their pictures.
    /// They go in here, once, so an entry the admin removes never comes back. An older program ignores the table.
    /// </summary>
    [DbContext(typeof(AdminDb))]
    [Migration("20261225120000_ShowcaseItems")]
    public partial class ShowcaseItems : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "showcase_items",
                schema: "admin",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    kind = table.Column<string>(type: "text", nullable: false),
                    address = table.Column<string>(type: "text", nullable: false),
                    name_fa = table.Column<string>(type: "text", nullable: false),
                    line_fa = table.Column<string>(type: "text", nullable: false),
                    alt_fa = table.Column<string>(type: "text", nullable: false),
                    name_en = table.Column<string>(type: "text", nullable: false),
                    line_en = table.Column<string>(type: "text", nullable: false),
                    alt_en = table.Column<string>(type: "text", nullable: false),
                    picture = table.Column<byte[]>(type: "bytea", nullable: false),
                    picture_type = table.Column<string>(type: "text", nullable: false),
                    picture_version = table.Column<int>(type: "integer", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table => table.PrimaryKey("pk_showcase_items", x => x.id));

            migrationBuilder.CreateIndex(
                name: "ix_showcase_items_address",
                schema: "admin",
                table: "showcase_items",
                column: "address",
                unique: true);

            using var entries = JsonDocument.Parse(Start("showcase.json"));
            var position = 0;
            foreach (var entry in entries.RootElement.EnumerateArray())
            {
                var (fa, en) = (entry.GetProperty("fa"), entry.GetProperty("en"));
                var kind = entry.GetProperty("kind").GetString() == "game" ? "Game" : "Site";
                migrationBuilder.Sql($"""
                    INSERT INTO admin.showcase_items
                        (kind, address, name_fa, line_fa, alt_fa, name_en, line_en, alt_en, picture, picture_type, picture_version, position)
                    VALUES ('{kind}', {Quoted(entry, "address")}, {Quoted(fa, "name")}, {Quoted(fa, "line")}, {Quoted(fa, "alt")},
                        {Quoted(en, "name")}, {Quoted(en, "line")}, {Quoted(en, "alt")},
                        decode('{Convert.ToHexString(Start(entry.GetProperty("picture").GetString()))}', 'hex'), 'image/webp', 1, {++position});
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "showcase_items", schema: "admin");
        }

        internal static string Quoted(JsonElement entry, string name) =>
            "'" + entry.GetProperty(name).GetString().Replace("'", "''", StringComparison.Ordinal) + "'";

        internal static byte[] Start(string file)
        {
            using var stream = typeof(ShowcaseItems).Assembly.GetManifestResourceStream("Dalan.Admin.Showcase." + file)
                ?? throw new InvalidOperationException($"{file} is not in the program.");
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            return bytes.ToArray();
        }
    }
}
