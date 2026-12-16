using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Iats.Modules.Wab.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RemoveWabSchemaAndEnvironment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "connection_id",
                schema: "wab_meta",
                table: "wab_table_master",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE wab_meta.wab_table_master AS t
                SET connection_id = s.connection_id
                FROM wab_meta.wab_schema_master AS s
                WHERE t.schema_id = s.id;
                """);

            migrationBuilder.DropForeignKey(
                name: "fk_wab_database_connection_environment_id",
                schema: "wab_meta",
                table: "wab_database_connection");

            migrationBuilder.DropForeignKey(
                name: "fk_wab_table_master_schema_id",
                schema: "wab_meta",
                table: "wab_table_master");

            migrationBuilder.DropIndex(
                name: "ix_wab_table_master_schema_id_table_name",
                schema: "wab_meta",
                table: "wab_table_master");

            migrationBuilder.DropIndex(
                name: "ix_wab_database_connection_environment_id",
                schema: "wab_meta",
                table: "wab_database_connection");

            migrationBuilder.DropColumn(
                name: "schema_id",
                schema: "wab_meta",
                table: "wab_table_master");

            migrationBuilder.DropColumn(
                name: "environment_id",
                schema: "wab_meta",
                table: "wab_database_connection");

            migrationBuilder.DropTable(
                name: "wab_schema_master",
                schema: "wab_meta");

            migrationBuilder.DropTable(
                name: "wab_environment_master",
                schema: "wab_meta");

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_master_connection_id",
                schema: "wab_meta",
                table: "wab_table_master",
                column: "connection_id");

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_master_table_name",
                schema: "wab_meta",
                table: "wab_table_master",
                column: "table_name",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_wab_table_master_connection_id",
                schema: "wab_meta",
                table: "wab_table_master",
                column: "connection_id",
                principalSchema: "wab_meta",
                principalTable: "wab_database_connection",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_wab_table_master_connection_id",
                schema: "wab_meta",
                table: "wab_table_master");

            migrationBuilder.DropIndex(
                name: "ix_wab_table_master_connection_id",
                schema: "wab_meta",
                table: "wab_table_master");

            migrationBuilder.DropIndex(
                name: "ix_wab_table_master_table_name",
                schema: "wab_meta",
                table: "wab_table_master");

            migrationBuilder.DropColumn(
                name: "connection_id",
                schema: "wab_meta",
                table: "wab_table_master");

            migrationBuilder.AddColumn<Guid>(
                name: "schema_id",
                schema: "wab_meta",
                table: "wab_table_master",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "environment_id",
                schema: "wab_meta",
                table: "wab_database_connection",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "wab_environment_master",
                schema: "wab_meta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    badge_css_class = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    is_production = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    requires_approval = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wab_environment_master", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "wab_schema_master",
                schema: "wab_meta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    application_module = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    is_system = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    schema_name = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "Active"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wab_schema_master", x => x.id);
                    table.ForeignKey(
                        name: "fk_wab_schema_master_connection_id",
                        column: x => x.connection_id,
                        principalSchema: "wab_meta",
                        principalTable: "wab_database_connection",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "wab_meta",
                table: "wab_environment_master",
                columns: new[] { "id", "badge_css_class", "code", "created_at", "created_by", "description", "is_active", "name", "sort_order", "updated_at", "updated_by" },
                values: new object[,]
                {
                    { new Guid("10000000-0000-0000-0000-000000000001"), "badge-dev", "DEV", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system", "Sandbox and active schema design environment.", true, "Development", 1, null, "system" },
                    { new Guid("10000000-0000-0000-0000-000000000002"), "badge-qa", "QA", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system", "Quality assurance and integration verification environment.", true, "QA", 2, null, "system" },
                    { new Guid("10000000-0000-0000-0000-000000000003"), "badge-uat", "UAT", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system", "User acceptance testing environment prior to production release.", true, "UAT", 3, null, "system" }
                });

            migrationBuilder.InsertData(
                schema: "wab_meta",
                table: "wab_environment_master",
                columns: new[] { "id", "badge_css_class", "code", "created_at", "created_by", "description", "is_active", "is_production", "name", "requires_approval", "sort_order", "updated_at", "updated_by" },
                values: new object[] { new Guid("10000000-0000-0000-0000-000000000004"), "badge-prod", "PROD", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "system", "Production environment requiring mandatory DBA/Reviewer approval.", true, true, "Production", true, 4, null, "system" });

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_master_schema_id_table_name",
                schema: "wab_meta",
                table: "wab_table_master",
                columns: new[] { "schema_id", "table_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wab_database_connection_environment_id",
                schema: "wab_meta",
                table: "wab_database_connection",
                column: "environment_id");

            migrationBuilder.CreateIndex(
                name: "ix_wab_environment_master_code",
                schema: "wab_meta",
                table: "wab_environment_master",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wab_environment_master_sort_order",
                schema: "wab_meta",
                table: "wab_environment_master",
                column: "sort_order");

            migrationBuilder.CreateIndex(
                name: "ix_wab_schema_master_connection_id_schema_name",
                schema: "wab_meta",
                table: "wab_schema_master",
                columns: new[] { "connection_id", "schema_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wab_schema_master_status",
                schema: "wab_meta",
                table: "wab_schema_master",
                column: "status");

            migrationBuilder.AddForeignKey(
                name: "fk_wab_database_connection_environment_id",
                schema: "wab_meta",
                table: "wab_database_connection",
                column: "environment_id",
                principalSchema: "wab_meta",
                principalTable: "wab_environment_master",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_wab_table_master_schema_id",
                schema: "wab_meta",
                table: "wab_table_master",
                column: "schema_id",
                principalSchema: "wab_meta",
                principalTable: "wab_schema_master",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
