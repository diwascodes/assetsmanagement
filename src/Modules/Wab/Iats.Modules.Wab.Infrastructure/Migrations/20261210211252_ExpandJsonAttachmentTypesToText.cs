using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Iats.Modules.Wab.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ExpandJsonAttachmentTypesToText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "json_attachment_types",
                schema: "wab_meta",
                table: "wab_column_master",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "json_attachment_types",
                schema: "wab_meta",
                table: "wab_column_master",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }
    }
}
