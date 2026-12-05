using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dalan.Notification.Data.Migrations
{
    /// <inheritdoc />
    public partial class SupportNoticeDeliveryKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "delivery_key",
                schema: "notification",
                table: "inbox",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_inbox_delivery_key",
                schema: "notification",
                table: "inbox",
                column: "delivery_key",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_inbox_delivery_key",
                schema: "notification",
                table: "inbox");

            migrationBuilder.DropColumn(
                name: "delivery_key",
                schema: "notification",
                table: "inbox");
        }
    }
}
