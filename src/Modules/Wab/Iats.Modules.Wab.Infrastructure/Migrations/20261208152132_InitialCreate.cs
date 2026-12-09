using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Iats.Modules.Wab.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "wab_meta");

            migrationBuilder.CreateTable(
                name: "wab_data_type_master",
                schema: "wab_meta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    type_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    pg_keyword = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    category = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    supports_length = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    default_length = table.Column<int>(type: "integer", nullable: true),
                    max_length = table.Column<int>(type: "integer", nullable: true),
                    supports_precision = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    default_precision = table.Column<int>(type: "integer", nullable: true),
                    max_precision = table.Column<int>(type: "integer", nullable: true),
                    supports_scale = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    default_scale = table.Column<int>(type: "integer", nullable: true),
                    min_scale = table.Column<int>(type: "integer", nullable: true),
                    max_scale = table.Column<int>(type: "integer", nullable: true),
                    supports_identity = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    allowed_identity_modes = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ui_input_hint = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, defaultValue: "text"),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wab_data_type_master", x => x.id);
                    table.CheckConstraint("chk_wab_data_type_master_scale_requires_precision", "NOT (supports_scale = true AND supports_precision = false)");
                });

            migrationBuilder.CreateTable(
                name: "wab_environment_master",
                schema: "wab_meta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    is_production = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    requires_approval = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    badge_css_class = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wab_environment_master", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "wab_database_connection",
                schema: "wab_meta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    environment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    connection_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    host = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    port = table.Column<int>(type: "integer", nullable: false, defaultValue: 5432),
                    database_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    username = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    password_secret_ref = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    ssl_mode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "Verify-Full"),
                    pg_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    last_latency_ms = table.Column<int>(type: "integer", nullable: true),
                    last_tested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_test_succeeded = table.Column<bool>(type: "boolean", nullable: true),
                    last_test_message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wab_database_connection", x => x.id);
                    table.CheckConstraint("chk_wab_database_connection_port_range", "port >= 1 AND port <= 65535");
                    table.ForeignKey(
                        name: "fk_wab_database_connection_environment_id",
                        column: x => x.environment_id,
                        principalSchema: "wab_meta",
                        principalTable: "wab_environment_master",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "wab_schema_master",
                schema: "wab_meta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    schema_name = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                    display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    application_module = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "Active"),
                    is_system = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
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

            migrationBuilder.CreateTable(
                name: "wab_table_master",
                schema: "wab_meta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    schema_id = table.Column<Guid>(type: "uuid", nullable: false),
                    table_name = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                    display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    application_module = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    table_type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, defaultValue: "Transactional"),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    audit_enabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "Draft"),
                    version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "v1.0"),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wab_table_master", x => x.id);
                    table.ForeignKey(
                        name: "fk_wab_table_master_schema_id",
                        column: x => x.schema_id,
                        principalSchema: "wab_meta",
                        principalTable: "wab_schema_master",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "wab_column_master",
                schema: "wab_meta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    table_id = table.Column<Guid>(type: "uuid", nullable: false),
                    data_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordinal_position = table.Column<int>(type: "integer", nullable: false),
                    column_name = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                    display_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    length = table.Column<int>(type: "integer", nullable: true),
                    precision = table.Column<int>(type: "integer", nullable: true),
                    scale = table.Column<int>(type: "integer", nullable: true),
                    is_primary_key = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    is_foreign_key = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    fk_reference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    is_nullable = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    is_unique = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    default_value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    identity_mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "NONE"),
                    in_grid = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    in_form = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_wab_column_master", x => x.id);
                    table.CheckConstraint("chk_wab_column_master_identity_mode", "identity_mode IN ('NONE', 'ALWAYS', 'BY DEFAULT')");
                    table.CheckConstraint("chk_wab_column_master_ordinal_pos", "ordinal_position > 0");
                    table.CheckConstraint("chk_wab_column_master_pk_not_null", "NOT (is_primary_key = true AND is_nullable = true)");
                    table.ForeignKey(
                        name: "fk_wab_column_master_data_type_id",
                        column: x => x.data_type_id,
                        principalSchema: "wab_meta",
                        principalTable: "wab_data_type_master",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_wab_column_master_table_id",
                        column: x => x.table_id,
                        principalSchema: "wab_meta",
                        principalTable: "wab_table_master",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "wab_meta",
                table: "wab_data_type_master",
                columns: new[] { "id", "allowed_identity_modes", "category", "created_at", "default_length", "default_precision", "default_scale", "is_active", "max_length", "max_precision", "max_scale", "min_scale", "pg_keyword", "sort_order", "supports_identity", "type_name", "ui_input_hint", "updated_at" },
                values: new object[,]
                {
                    { new Guid("20000000-0000-0000-0000-000000000001"), "ALWAYS,BY DEFAULT", "Numeric", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "SMALLINT", 1, true, "SMALLINT", "number", null },
                    { new Guid("20000000-0000-0000-0000-000000000002"), "ALWAYS,BY DEFAULT", "Numeric", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "INTEGER", 2, true, "INTEGER", "number", null },
                    { new Guid("20000000-0000-0000-0000-000000000003"), "ALWAYS,BY DEFAULT", "Numeric", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "BIGINT", 3, true, "BIGINT", "number", null }
                });

            migrationBuilder.InsertData(
                schema: "wab_meta",
                table: "wab_data_type_master",
                columns: new[] { "id", "allowed_identity_modes", "category", "created_at", "default_length", "default_precision", "default_scale", "is_active", "max_length", "max_precision", "max_scale", "min_scale", "pg_keyword", "sort_order", "supports_precision", "supports_scale", "type_name", "ui_input_hint", "updated_at" },
                values: new object[,]
                {
                    { new Guid("20000000-0000-0000-0000-000000000004"), null, "Numeric", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 12, 2, true, null, 1000, 1000, 0, "NUMERIC", 4, true, true, "NUMERIC", "number", null },
                    { new Guid("20000000-0000-0000-0000-000000000005"), null, "Numeric", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, 12, 2, true, null, 1000, 1000, 0, "DECIMAL", 5, true, true, "DECIMAL", "number", null }
                });

            migrationBuilder.InsertData(
                schema: "wab_meta",
                table: "wab_data_type_master",
                columns: new[] { "id", "allowed_identity_modes", "category", "created_at", "default_length", "default_precision", "default_scale", "is_active", "max_length", "max_precision", "max_scale", "min_scale", "pg_keyword", "sort_order", "type_name", "ui_input_hint", "updated_at" },
                values: new object[,]
                {
                    { new Guid("20000000-0000-0000-0000-000000000006"), null, "Numeric", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "REAL", 6, "REAL", "number", null },
                    { new Guid("20000000-0000-0000-0000-000000000007"), null, "Numeric", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "DOUBLE PRECISION", 7, "DOUBLE PRECISION", "number", null }
                });

            migrationBuilder.InsertData(
                schema: "wab_meta",
                table: "wab_data_type_master",
                columns: new[] { "id", "allowed_identity_modes", "category", "created_at", "default_length", "default_precision", "default_scale", "is_active", "max_length", "max_precision", "max_scale", "min_scale", "pg_keyword", "sort_order", "supports_length", "type_name", "ui_input_hint", "updated_at" },
                values: new object[,]
                {
                    { new Guid("20000000-0000-0000-0000-000000000008"), null, "Character", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1, null, null, true, 10485760, null, null, null, "CHAR", 8, true, "CHAR", "text", null },
                    { new Guid("20000000-0000-0000-0000-000000000009"), null, "Character", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 100, null, null, true, 10485760, null, null, null, "VARCHAR", 9, true, "VARCHAR", "text", null }
                });

            migrationBuilder.InsertData(
                schema: "wab_meta",
                table: "wab_data_type_master",
                columns: new[] { "id", "allowed_identity_modes", "category", "created_at", "default_length", "default_precision", "default_scale", "is_active", "max_length", "max_precision", "max_scale", "min_scale", "pg_keyword", "sort_order", "type_name", "ui_input_hint", "updated_at" },
                values: new object[,]
                {
                    { new Guid("20000000-0000-0000-0000-000000000010"), null, "Character", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "TEXT", 10, "TEXT", "textarea", null },
                    { new Guid("20000000-0000-0000-0000-000000000011"), null, "Date/Time", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "DATE", 11, "DATE", "date", null },
                    { new Guid("20000000-0000-0000-0000-000000000012"), null, "Date/Time", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "TIME", 12, "TIME", "time", null },
                    { new Guid("20000000-0000-0000-0000-000000000013"), null, "Date/Time", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "TIMESTAMP", 13, "TIMESTAMP", "datetime-local", null },
                    { new Guid("20000000-0000-0000-0000-000000000014"), null, "Date/Time", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "TIMESTAMPTZ", 14, "TIMESTAMPTZ", "datetime-local", null },
                    { new Guid("20000000-0000-0000-0000-000000000015"), null, "Boolean", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "BOOLEAN", 15, "BOOLEAN", "checkbox", null },
                    { new Guid("20000000-0000-0000-0000-000000000016"), null, "Binary", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "BYTEA", 16, "BYTEA", "file", null },
                    { new Guid("20000000-0000-0000-0000-000000000017"), null, "UUID", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "UUID", 17, "UUID", "text", null },
                    { new Guid("20000000-0000-0000-0000-000000000018"), null, "JSON", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "JSON", 18, "JSON", "json", null },
                    { new Guid("20000000-0000-0000-0000-000000000019"), null, "JSON", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "JSONB", 19, "JSONB", "json", null },
                    { new Guid("20000000-0000-0000-0000-000000000020"), null, "XML", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "XML", 20, "XML", "textarea", null },
                    { new Guid("20000000-0000-0000-0000-000000000021"), null, "Array", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "TEXT[]", 21, "TEXT[]", "text", null },
                    { new Guid("20000000-0000-0000-0000-000000000022"), null, "Array", new DateTimeOffset(new DateTime(2026, 12, 8, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, null, true, null, null, null, null, "INTEGER[]", 22, "INTEGER[]", "text", null }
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
                name: "ix_wab_column_master_data_type_id",
                schema: "wab_meta",
                table: "wab_column_master",
                column: "data_type_id");

            migrationBuilder.CreateIndex(
                name: "ix_wab_column_master_table_id_column_name",
                schema: "wab_meta",
                table: "wab_column_master",
                columns: new[] { "table_id", "column_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wab_column_master_table_id_ordinal_position",
                schema: "wab_meta",
                table: "wab_column_master",
                columns: new[] { "table_id", "ordinal_position" });

            migrationBuilder.CreateIndex(
                name: "ix_wab_data_type_master_category",
                schema: "wab_meta",
                table: "wab_data_type_master",
                column: "category");

            migrationBuilder.CreateIndex(
                name: "ix_wab_data_type_master_sort_order",
                schema: "wab_meta",
                table: "wab_data_type_master",
                column: "sort_order");

            migrationBuilder.CreateIndex(
                name: "ix_wab_data_type_master_type_name",
                schema: "wab_meta",
                table: "wab_data_type_master",
                column: "type_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wab_database_connection_connection_name",
                schema: "wab_meta",
                table: "wab_database_connection",
                column: "connection_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wab_database_connection_environment_id",
                schema: "wab_meta",
                table: "wab_database_connection",
                column: "environment_id");

            migrationBuilder.CreateIndex(
                name: "ix_wab_database_connection_is_active",
                schema: "wab_meta",
                table: "wab_database_connection",
                column: "is_active");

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

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_master_schema_id_table_name",
                schema: "wab_meta",
                table: "wab_table_master",
                columns: new[] { "schema_id", "table_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_wab_table_master_status",
                schema: "wab_meta",
                table: "wab_table_master",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "wab_column_master",
                schema: "wab_meta");

            migrationBuilder.DropTable(
                name: "wab_data_type_master",
                schema: "wab_meta");

            migrationBuilder.DropTable(
                name: "wab_table_master",
                schema: "wab_meta");

            migrationBuilder.DropTable(
                name: "wab_schema_master",
                schema: "wab_meta");

            migrationBuilder.DropTable(
                name: "wab_database_connection",
                schema: "wab_meta");

            migrationBuilder.DropTable(
                name: "wab_environment_master",
                schema: "wab_meta");
        }
    }
}
