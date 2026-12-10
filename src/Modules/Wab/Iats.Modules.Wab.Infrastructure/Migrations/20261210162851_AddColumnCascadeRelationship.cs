using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Iats.Modules.Wab.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddColumnCascadeRelationship : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "cascade_filter_column",
                schema: "wab_meta",
                table: "wab_column_master",
                type: "character varying(63)",
                maxLength: 63,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "parent_column_name",
                schema: "wab_meta",
                table: "wab_column_master",
                type: "character varying(63)",
                maxLength: 63,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "cascade_filter_column",
                schema: "wab_meta",
                table: "wab_column_master");

            migrationBuilder.DropColumn(
                name: "parent_column_name",
                schema: "wab_meta",
                table: "wab_column_master");
        }
    }
}
