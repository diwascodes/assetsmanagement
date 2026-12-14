-- Provision the WAB Metadata Schema (PostgreSQL)
-- Isolates all WAB Studio foundation metadata tables inside the dedicated `wab_meta` schema,
-- separate from business data schemas.
-- Safe to re-run (idempotent). Keep synchronized with WabDbContext configurations and EF Core migrations.

CREATE SCHEMA IF NOT EXISTS wab_meta;

-- 1. Environment Master (DEV, QA, UAT, PROD)
CREATE TABLE IF NOT EXISTS wab_meta.wab_environment_master (
    id                uuid                     NOT NULL DEFAULT gen_random_uuid(),
    code              character varying(20)    NOT NULL,
    name              character varying(100)   NOT NULL,
    description       character varying(500)   NULL,
    sort_order        integer                  NOT NULL DEFAULT 0,
    is_production     boolean                  NOT NULL DEFAULT false,
    requires_approval boolean                  NOT NULL DEFAULT false,
    badge_css_class   character varying(50)    NULL,
    is_active         boolean                  NOT NULL DEFAULT true,
    created_at        timestamp with time zone NOT NULL DEFAULT now(),
    updated_at        timestamp with time zone NULL,
    created_by        character varying(100)   NULL,
    updated_by        character varying(100)   NULL,

    CONSTRAINT pk_wab_environment_master PRIMARY KEY (id)
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_wab_environment_master_code
    ON wab_meta.wab_environment_master (code);

CREATE INDEX IF NOT EXISTS ix_wab_environment_master_sort_order
    ON wab_meta.wab_environment_master (sort_order);

-- 2. Supported PostgreSQL Data Type Master (22 types with length, precision, scale, identity rules)
CREATE TABLE IF NOT EXISTS wab_meta.wab_data_type_master (
    id                     uuid                     NOT NULL DEFAULT gen_random_uuid(),
    type_name              character varying(50)    NOT NULL,
    pg_keyword             character varying(60)    NOT NULL,
    category               character varying(40)    NOT NULL,
    supports_length        boolean                  NOT NULL DEFAULT false,
    default_length         integer                  NULL,
    max_length             integer                  NULL,
    supports_precision     boolean                  NOT NULL DEFAULT false,
    default_precision      integer                  NULL,
    max_precision          integer                  NULL,
    supports_scale         boolean                  NOT NULL DEFAULT false,
    default_scale          integer                  NULL,
    min_scale              integer                  NULL,
    max_scale              integer                  NULL,
    supports_identity      boolean                  NOT NULL DEFAULT false,
    allowed_identity_modes character varying(50)    NULL,
    ui_input_hint          character varying(40)    NOT NULL DEFAULT 'text',
    sort_order             integer                  NOT NULL DEFAULT 0,
    is_active              boolean                  NOT NULL DEFAULT true,
    created_at             timestamp with time zone NOT NULL DEFAULT now(),
    updated_at             timestamp with time zone NULL,

    CONSTRAINT pk_wab_data_type_master PRIMARY KEY (id),
    CONSTRAINT chk_wab_data_type_master_scale_requires_precision
        CHECK (NOT (supports_scale = true AND supports_precision = false))
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_wab_data_type_master_type_name
    ON wab_meta.wab_data_type_master (type_name);

CREATE INDEX IF NOT EXISTS ix_wab_data_type_master_category
    ON wab_meta.wab_data_type_master (category);

CREATE INDEX IF NOT EXISTS ix_wab_data_type_master_sort_order
    ON wab_meta.wab_data_type_master (sort_order);

-- 3. Database Connection Master
CREATE TABLE IF NOT EXISTS wab_meta.wab_database_connection (
    id                  uuid                     NOT NULL DEFAULT gen_random_uuid(),
    environment_id      uuid                     NOT NULL,
    connection_name     character varying(100)   NOT NULL,
    host                character varying(255)   NOT NULL,
    port                integer                  NOT NULL DEFAULT 5432,
    database_name       character varying(128)   NOT NULL,
    username            character varying(128)   NOT NULL,
    password_secret_ref character varying(255)   NULL,
    ssl_mode            character varying(30)    NOT NULL DEFAULT 'Verify-Full',
    pg_version          character varying(50)    NULL,
    last_latency_ms     integer                  NULL,
    last_tested_at      timestamp with time zone NULL,
    last_test_succeeded boolean                  NULL,
    last_test_message   character varying(500)   NULL,
    is_active           boolean                  NOT NULL DEFAULT true,
    created_at          timestamp with time zone NOT NULL DEFAULT now(),
    updated_at          timestamp with time zone NULL,
    created_by          character varying(100)   NULL,
    updated_by          character varying(100)   NULL,

    CONSTRAINT pk_wab_database_connection PRIMARY KEY (id),
    CONSTRAINT fk_wab_database_connection_environment_id
        FOREIGN KEY (environment_id) REFERENCES wab_meta.wab_environment_master (id) ON DELETE RESTRICT,
    CONSTRAINT chk_wab_database_connection_port_range
        CHECK (port >= 1 AND port <= 65535)
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_wab_database_connection_name
    ON wab_meta.wab_database_connection (connection_name);

CREATE INDEX IF NOT EXISTS ix_wab_database_connection_environment_id
    ON wab_meta.wab_database_connection (environment_id);

CREATE INDEX IF NOT EXISTS ix_wab_database_connection_is_active
    ON wab_meta.wab_database_connection (is_active);

-- 4. Schema Master
CREATE TABLE IF NOT EXISTS wab_meta.wab_schema_master (
    id                 uuid                     NOT NULL DEFAULT gen_random_uuid(),
    connection_id      uuid                     NOT NULL,
    schema_name        character varying(63)    NOT NULL,
    display_name       character varying(150)   NOT NULL,
    application_module character varying(120)   NOT NULL,
    description        character varying(1000)  NULL,
    status             character varying(30)    NOT NULL DEFAULT 'Active',
    is_system          boolean                  NOT NULL DEFAULT false,
    is_active          boolean                  NOT NULL DEFAULT true,
    created_at         timestamp with time zone NOT NULL DEFAULT now(),
    updated_at         timestamp with time zone NULL,
    created_by         character varying(100)   NULL,
    updated_by         character varying(100)   NULL,

    CONSTRAINT pk_wab_schema_master PRIMARY KEY (id),
    CONSTRAINT fk_wab_schema_master_connection_id
        FOREIGN KEY (connection_id) REFERENCES wab_meta.wab_database_connection (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_wab_schema_master_conn_schema
    ON wab_meta.wab_schema_master (connection_id, schema_name);

CREATE INDEX IF NOT EXISTS ix_wab_schema_master_status
    ON wab_meta.wab_schema_master (status);

-- 5. Table Master
CREATE TABLE IF NOT EXISTS wab_meta.wab_table_master (
    id                 uuid                     NOT NULL DEFAULT gen_random_uuid(),
    schema_id          uuid                     NOT NULL,
    table_name         character varying(63)    NOT NULL,
    display_name       character varying(150)   NOT NULL,
    application_module character varying(120)   NOT NULL,
    table_type         character varying(40)    NOT NULL DEFAULT 'Transactional',
    is_lookup          boolean                  NOT NULL DEFAULT false,
    asset_category     character varying(30)    NULL,
    description        character varying(1000)  NULL,
    audit_enabled      boolean                  NOT NULL DEFAULT true,
    status             character varying(30)    NOT NULL DEFAULT 'Draft',
    version            character varying(20)    NOT NULL DEFAULT 'v1.0',
    is_active          boolean                  NOT NULL DEFAULT true,
    created_at         timestamp with time zone NOT NULL DEFAULT now(),
    updated_at         timestamp with time zone NULL,
    created_by         character varying(100)   NULL,
    updated_by         character varying(100)   NULL,

    CONSTRAINT pk_wab_table_master PRIMARY KEY (id),
    CONSTRAINT fk_wab_table_master_schema_id
        FOREIGN KEY (schema_id) REFERENCES wab_meta.wab_schema_master (id) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_wab_table_master_schema_table
    ON wab_meta.wab_table_master (schema_id, table_name);

CREATE INDEX IF NOT EXISTS ix_wab_table_master_status
    ON wab_meta.wab_table_master (status);

-- 6. Column Master
CREATE TABLE IF NOT EXISTS wab_meta.wab_column_master (
    id               uuid                     NOT NULL DEFAULT gen_random_uuid(),
    table_id         uuid                     NOT NULL,
    data_type_id     uuid                     NOT NULL,
    ordinal_position integer                  NOT NULL,
    column_name      character varying(63)    NOT NULL,
    display_name     character varying(150)   NOT NULL,
    description      character varying(1000)  NULL,
    length           integer                  NULL,
    precision        integer                  NULL,
    scale            integer                  NULL,
    is_primary_key   boolean                  NOT NULL DEFAULT false,
    is_foreign_key        boolean                  NOT NULL DEFAULT false,
    fk_reference          character varying(200)   NULL,
    parent_column_name    character varying(63)    NULL,
    cascade_filter_column character varying(63)    NULL,
    is_nullable      boolean                  NOT NULL DEFAULT true,
    is_unique        boolean                  NOT NULL DEFAULT false,
    default_value    character varying(500)   NULL,
    identity_mode    character varying(20)    NOT NULL DEFAULT 'NONE',
    in_grid          boolean                  NOT NULL DEFAULT true,
    in_form          boolean                  NOT NULL DEFAULT true,
    is_filterable    boolean                  NOT NULL DEFAULT false,
    is_sortable      boolean                  NOT NULL DEFAULT false,
    is_encrypted          boolean                  NOT NULL DEFAULT false,
    is_json_attachment    boolean                  NOT NULL DEFAULT false,
    json_attachment_types text                     NULL,
    is_active             boolean                  NOT NULL DEFAULT true,
    created_at       timestamp with time zone NOT NULL DEFAULT now(),
    updated_at       timestamp with time zone NULL,
    created_by       character varying(100)   NULL,
    updated_by       character varying(100)   NULL,

    CONSTRAINT pk_wab_column_master PRIMARY KEY (id),
    CONSTRAINT fk_wab_column_master_table_id
        FOREIGN KEY (table_id) REFERENCES wab_meta.wab_table_master (id) ON DELETE CASCADE,
    CONSTRAINT fk_wab_column_master_data_type_id
        FOREIGN KEY (data_type_id) REFERENCES wab_meta.wab_data_type_master (id) ON DELETE RESTRICT,
    CONSTRAINT chk_wab_column_master_identity_mode
        CHECK (identity_mode IN ('NONE', 'ALWAYS', 'BY DEFAULT')),
    CONSTRAINT chk_wab_column_master_pk_not_null
        CHECK (NOT (is_primary_key = true AND is_nullable = true)),
    CONSTRAINT chk_wab_column_master_ordinal_pos
        CHECK (ordinal_position > 0)
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_wab_column_master_table_col
    ON wab_meta.wab_column_master (table_id, column_name);

CREATE INDEX IF NOT EXISTS ix_wab_column_master_table_ordinal
    ON wab_meta.wab_column_master (table_id, ordinal_position);

-- 7. Child Sections (1-to-Many Master-Detail Configuration)
CREATE TABLE IF NOT EXISTS wab_meta.wab_table_child_section (
    id                   uuid                     NOT NULL DEFAULT gen_random_uuid(),
    parent_table_id      uuid                     NOT NULL,
    child_table_id       uuid                     NOT NULL,
    child_fk_column_name character varying(63)    NOT NULL,
    section_title        character varying(150)   NOT NULL,
    filter_column_name   character varying(63)    NULL,
    filter_value         character varying(200)   NULL,
    supports_upload      boolean                  NOT NULL DEFAULT false,
    allow_multiple_files boolean                  NOT NULL DEFAULT true,
    allowed_extensions   character varying(500)   NULL,
    max_file_size_mb     integer                  NOT NULL DEFAULT 10,
    allow_add            boolean                  NOT NULL DEFAULT true,
    allow_edit           boolean                  NOT NULL DEFAULT true,
    allow_delete         boolean                  NOT NULL DEFAULT true,
    sort_order           integer                  NOT NULL DEFAULT 1,
    is_active            boolean                  NOT NULL DEFAULT true,
    created_at           timestamp with time zone NOT NULL DEFAULT now(),
    updated_at           timestamp with time zone NULL,
    created_by           character varying(100)   NULL,
    updated_by           character varying(100)   NULL,

    CONSTRAINT pk_wab_table_child_section PRIMARY KEY (id),
    CONSTRAINT fk_wab_child_section_parent_table_id
        FOREIGN KEY (parent_table_id) REFERENCES wab_meta.wab_table_master (id) ON DELETE CASCADE,
    CONSTRAINT fk_wab_child_section_child_table_id
        FOREIGN KEY (child_table_id) REFERENCES wab_meta.wab_table_master (id) ON DELETE CASCADE,
    CONSTRAINT chk_wab_child_section_not_self CHECK (parent_table_id <> child_table_id),
    CONSTRAINT chk_wab_child_section_max_file_size CHECK (max_file_size_mb >= 1 AND max_file_size_mb <= 100),
    CONSTRAINT chk_wab_child_section_sort_order CHECK (sort_order > 0)
);

CREATE UNIQUE INDEX IF NOT EXISTS uq_wab_child_section_parent_title
    ON wab_meta.wab_table_child_section (parent_table_id, section_title);

CREATE INDEX IF NOT EXISTS ix_wab_child_section_parent_child_fk
    ON wab_meta.wab_table_child_section (parent_table_id, child_table_id, child_fk_column_name);

CREATE INDEX IF NOT EXISTS ix_wab_child_section_parent_sort
    ON wab_meta.wab_table_child_section (parent_table_id, sort_order);

-- 8. Record Attachments (1-to-Many On-Disk File Metadata)
CREATE TABLE IF NOT EXISTS wab_meta.wab_record_attachment (
    id                 uuid                     NOT NULL DEFAULT gen_random_uuid(),
    table_id           uuid                     NOT NULL,
    table_name         character varying(130)   NULL,
    record_key         character varying(100)   NOT NULL,
    child_section_id   uuid                     NULL,
    document_type      character varying(150)   NULL,
    original_file_name character varying(255)   NOT NULL,
    stored_file_name   character varying(255)   NOT NULL,
    relative_path      character varying(500)   NOT NULL,
    content_type       character varying(150)   NOT NULL DEFAULT 'application/octet-stream',
    size_bytes         bigint                   NOT NULL,
    created_at         timestamp with time zone NOT NULL DEFAULT now(),
    updated_at         timestamp with time zone NULL,
    created_by         character varying(100)   NULL,

    CONSTRAINT pk_wab_record_attachment PRIMARY KEY (id)
);

CREATE INDEX IF NOT EXISTS ix_wab_record_attachment_table_key
    ON wab_meta.wab_record_attachment (table_id, record_key);

CREATE INDEX IF NOT EXISTS ix_wab_record_attachment_child_section
    ON wab_meta.wab_record_attachment (child_section_id);

-- Seed Data: 4 Environments (DEV, QA, UAT, PROD)
INSERT INTO wab_meta.wab_environment_master
    (id, code, name, description, sort_order, is_production, requires_approval, badge_css_class, is_active, created_at, created_by)
VALUES
    ('10000000-0000-0000-0000-000000000001', 'DEV',  'Development', 'Sandbox and active schema design environment.', 1, false, false, 'badge-dev',  true, '2026-12-08T00:00:00Z', 'system'),
    ('10000000-0000-0000-0000-000000000002', 'QA',   'QA',          'Quality assurance and integration verification environment.', 2, false, false, 'badge-qa',   true, '2026-12-08T00:00:00Z', 'system'),
    ('10000000-0000-0000-0000-000000000003', 'UAT',  'UAT',         'User acceptance testing environment prior to production release.', 3, false, false, 'badge-uat',  true, '2026-12-08T00:00:00Z', 'system'),
    ('10000000-0000-0000-0000-000000000004', 'PROD', 'Production',  'Production environment requiring mandatory DBA/Reviewer approval.', 4, true,  true,  'badge-prod', true, '2026-12-08T00:00:00Z', 'system')
ON CONFLICT (code) DO NOTHING;

-- Seed Data: 22 Supported PostgreSQL Data Types
INSERT INTO wab_meta.wab_data_type_master
    (id, type_name, pg_keyword, category, supports_length, default_length, max_length, supports_precision, default_precision, max_precision, supports_scale, default_scale, min_scale, max_scale, supports_identity, allowed_identity_modes, ui_input_hint, sort_order, is_active, created_at)
VALUES
    ('20000000-0000-0000-0000-000000000001', 'SMALLINT',         'SMALLINT',         'Numeric',   false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, true,  'ALWAYS,BY DEFAULT', 'number',         1,  true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000002', 'INTEGER',          'INTEGER',          'Numeric',   false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, true,  'ALWAYS,BY DEFAULT', 'number',         2,  true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000003', 'BIGINT',           'BIGINT',           'Numeric',   false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, true,  'ALWAYS,BY DEFAULT', 'number',         3,  true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000004', 'NUMERIC',          'NUMERIC',          'Numeric',   false, NULL, NULL,     true,  12,   1000, true,  2,    0,    1000, false, NULL,                'number',         4,  true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000005', 'DECIMAL',          'DECIMAL',          'Numeric',   false, NULL, NULL,     true,  12,   1000, true,  2,    0,    1000, false, NULL,                'number',         5,  true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000006', 'REAL',             'REAL',             'Numeric',   false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'number',         6,  true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000007', 'DOUBLE PRECISION', 'DOUBLE PRECISION', 'Numeric',   false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'number',         7,  true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000008', 'CHAR',             'CHAR',             'Character', true,  1,    10485760, false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'text',           8,  true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000009', 'VARCHAR',          'VARCHAR',          'Character', true,  100,  10485760, false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'text',           9,  true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000010', 'TEXT',             'TEXT',             'Character', false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'textarea',       10, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000011', 'DATE',             'DATE',             'Date/Time', false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'date',           11, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000012', 'TIME',             'TIME',             'Date/Time', false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'time',           12, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000013', 'TIMESTAMP',        'TIMESTAMP',        'Date/Time', false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'datetime-local', 13, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000014', 'TIMESTAMPTZ',      'TIMESTAMPTZ',      'Date/Time', false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'datetime-local', 14, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000015', 'BOOLEAN',          'BOOLEAN',          'Boolean',   false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'checkbox',       15, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000016', 'BYTEA',            'BYTEA',            'Binary',    false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'file',           16, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000017', 'UUID',             'UUID',             'UUID',      false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'text',           17, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000018', 'JSON',             'JSON',             'JSON',      false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'json',           18, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000019', 'JSONB',            'JSONB',            'JSON',      false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'json',           19, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000020', 'XML',              'XML',              'XML',       false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'textarea',       20, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000021', 'TEXT[]',           'TEXT[]',           'Array',     false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'text',           21, true, '2026-12-08T00:00:00Z'),
    ('20000000-0000-0000-0000-000000000022', 'INTEGER[]',        'INTEGER[]',        'Array',     false, NULL, NULL,     false, NULL, NULL, false, NULL, NULL, NULL, false, NULL,                'text',           22, true, '2026-12-08T00:00:00Z')
ON CONFLICT (type_name) DO NOTHING;
