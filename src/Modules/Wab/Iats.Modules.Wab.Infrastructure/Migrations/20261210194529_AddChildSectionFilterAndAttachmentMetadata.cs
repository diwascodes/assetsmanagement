using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Iats.Modules.Wab.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddChildSectionFilterAndAttachmentMetadata : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_wab_table_child_section_parent_table_id_child_table_id_chil",
                schema: "wab_meta",
                table: "wab_table_child_section");

            migrationBuilder.AddColumn<string>(
                name: "filter_column_name",
                schema: "wab_meta",
                table: "wab_table_child_section",
                type: "character varying(63)",
                maxLength: 63,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "filter_value",
                schema: "wab_meta",
                table: "wab_table_child_section",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "document_type",
                schema: "wab_meta",
                table: "wab_record_attachment",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "table_name",
                schema: "wab_meta",
                table: "wab_record_attachment",
                type: "character varying(130)",
                maxLength: 130,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_child_section_parent_table_id_child_table_id_chil",
                schema: "wab_meta",
                table: "wab_table_child_section",
                columns: new[] { "parent_table_id", "child_table_id", "child_fk_column_name" });

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_child_section_parent_table_id_section_title",
                schema: "wab_meta",
                table: "wab_table_child_section",
                columns: new[] { "parent_table_id", "section_title" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_wab_table_child_section_parent_table_id_child_table_id_chil",
                schema: "wab_meta",
                table: "wab_table_child_section");

            migrationBuilder.DropIndex(
                name: "ix_wab_table_child_section_parent_table_id_section_title",
                schema: "wab_meta",
                table: "wab_table_child_section");

            migrationBuilder.DropColumn(
                name: "filter_column_name",
                schema: "wab_meta",
                table: "wab_table_child_section");

            migrationBuilder.DropColumn(
                name: "filter_value",
                schema: "wab_meta",
                table: "wab_table_child_section");

            migrationBuilder.DropColumn(
                name: "document_type",
                schema: "wab_meta",
                table: "wab_record_attachment");

            migrationBuilder.DropColumn(
                name: "table_name",
                schema: "wab_meta",
                table: "wab_record_attachment");

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_child_section_parent_table_id_child_table_id_chil",
                schema: "wab_meta",
                table: "wab_table_child_section",
                columns: new[] { "parent_table_id", "child_table_id", "child_fk_column_name" },
                unique: true);
        }
    }
}
