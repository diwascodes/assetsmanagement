using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Iats.Modules.Wab.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddColumnFilterSortEncryption : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_encrypted",
                schema: "wab_meta",
                table: "wab_column_master",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_filterable",
                schema: "wab_meta",
                table: "wab_column_master",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_sortable",
                schema: "wab_meta",
                table: "wab_column_master",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "is_encrypted",
                schema: "wab_meta",
                table: "wab_column_master");

            migrationBuilder.DropColumn(
                name: "is_filterable",
                schema: "wab_meta",
                table: "wab_column_master");

            migrationBuilder.DropColumn(
                name: "is_sortable",
                schema: "wab_meta",
                table: "wab_column_master");
        }
    }
}
