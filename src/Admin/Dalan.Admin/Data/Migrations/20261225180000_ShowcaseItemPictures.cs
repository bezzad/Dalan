using System;
using System.IO;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Admin.Data.Migrations
{
    /// <summary>
    /// ADM-41: a picture for each language, and the English pictures of the entries that were moved in (ADM-36). Only an entry
    /// that still has its first picture gets one. An older program ignores the columns and shows the first picture.
    /// </summary>
    [DbContext(typeof(AdminDb))]
    [Migration("20261225180000_ShowcaseItemPictures")]
    public partial class ShowcaseItemPictures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "picture_lang", schema: "admin", table: "showcase_items", type: "text", nullable: true);
            migrationBuilder.AddColumn<byte[]>(name: "picture_en", schema: "admin", table: "showcase_items", type: "bytea", nullable: true);
            migrationBuilder.AddColumn<string>(name: "picture_en_type", schema: "admin", table: "showcase_items", type: "text", nullable: true);

            using var entries = JsonDocument.Parse(ShowcaseItems.Start("showcase-en.json"));
            foreach (var entry in entries.RootElement.EnumerateArray())
            {
                var address = ShowcaseItems.Quoted(entry, "address");
                if (entry.TryGetProperty("alt", out _))
                {
                    migrationBuilder.Sql($"""
                        UPDATE admin.showcase_items SET alt_en = {ShowcaseItems.Quoted(entry, "alt")}
                        WHERE address = {address} AND picture_version = 1 AND alt_en = {ShowcaseItems.Quoted(entry, "old_alt")};
                        """);
                }

                migrationBuilder.Sql($"""
                    UPDATE admin.showcase_items SET picture_lang = 'fa', picture_version = 2, picture_en_type = 'image/webp',
                        picture_en = decode('{Convert.ToHexString(ShowcaseItems.Start(entry.GetProperty("picture").GetString()))}', 'hex')
                    WHERE address = {address} AND picture_version = 1;
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "picture_en_type", schema: "admin", table: "showcase_items");
            migrationBuilder.DropColumn(name: "picture_en", schema: "admin", table: "showcase_items");
            migrationBuilder.DropColumn(name: "picture_lang", schema: "admin", table: "showcase_items");
        }
    }
}
