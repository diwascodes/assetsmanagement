using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Iats.Modules.Wab.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddChildSectionsAndAttachments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "wab_record_attachment",
                schema: "wab_meta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    table_id = table.Column<Guid>(type: "uuid", nullable: false),
                    record_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    child_section_id = table.Column<Guid>(type: "uuid", nullable: true),
                    original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    stored_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    relative_path = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    content_type = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, defaultValue: "application/octet-stream"),
                    size_bytes = table.Column<long>(type: "bigint", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wab_record_attachment", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "wab_table_child_section",
                schema: "wab_meta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    parent_table_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_table_id = table.Column<Guid>(type: "uuid", nullable: false),
                    child_fk_column_name = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                    section_title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    supports_upload = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    allow_multiple_files = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    allowed_extensions = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    max_file_size_mb = table.Column<int>(type: "integer", nullable: false, defaultValue: 10),
                    allow_add = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    allow_edit = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    allow_delete = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wab_table_child_section", x => x.id);
                    table.CheckConstraint("chk_wab_child_section_max_file_size", "max_file_size_mb >= 1 AND max_file_size_mb <= 100");
                    table.CheckConstraint("chk_wab_child_section_not_self", "parent_table_id <> child_table_id");
                    table.CheckConstraint("chk_wab_child_section_sort_order", "sort_order > 0");
                    table.ForeignKey(
                        name: "fk_wab_child_section_child_table_id",
                        column: x => x.child_table_id,
                        principalSchema: "wab_meta",
                        principalTable: "wab_table_master",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_wab_child_section_parent_table_id",
                        column: x => x.parent_table_id,
                        principalSchema: "wab_meta",
                        principalTable: "wab_table_master",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_wab_record_attachment_child_section_id",
                schema: "wab_meta",
                table: "wab_record_attachment",
                column: "child_section_id");

            migrationBuilder.CreateIndex(
                name: "ix_wab_record_attachment_table_id_record_key",
                schema: "wab_meta",
                table: "wab_record_attachment",
                columns: new[] { "table_id", "record_key" });

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_child_section_child_table_id",
                schema: "wab_meta",
                table: "wab_table_child_section",
                column: "child_table_id");

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_child_section_parent_table_id_child_table_id_chil",
                schema: "wab_meta",
                table: "wab_table_child_section",
                columns: new[] { "parent_table_id", "child_table_id", "child_fk_column_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_child_section_parent_table_id_sort_order",
                schema: "wab_meta",
                table: "wab_table_child_section",
                columns: new[] { "parent_table_id", "sort_order" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "wab_record_attachment",
                schema: "wab_meta");

            migrationBuilder.DropTable(
                name: "wab_table_child_section",
                schema: "wab_meta");
        }
    }
}
