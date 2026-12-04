using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Symposium.Storage.Migrations
{
    /// <inheritdoc />
    public partial class AddLegacyArchiveVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "legacy_archive_published",
                table: "articles",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "legacy_archive_published",
                table: "articles");
        }
    }
}
