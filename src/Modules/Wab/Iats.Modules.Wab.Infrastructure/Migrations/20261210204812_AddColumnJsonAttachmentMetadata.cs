using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Iats.Modules.Wab.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddColumnJsonAttachmentMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_json_attachment",
                schema: "wab_meta",
                table: "wab_column_master",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "json_attachment_types",
                schema: "wab_meta",
                table: "wab_column_master",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_json_attachment",
                schema: "wab_meta",
                table: "wab_column_master");

            migrationBuilder.DropColumn(
                name: "json_attachment_types",
                schema: "wab_meta",
                table: "wab_column_master");
        }
    }
}
