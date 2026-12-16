using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Iats.Modules.Wab.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddColumnIsRequired : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_required",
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
                name: "is_required",
                schema: "wab_meta",
                table: "wab_column_master");
        }
    }
}
