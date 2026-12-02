-- Database-First SQL script for the Assets module (PostgreSQL)
-- Run this script directly against your PostgreSQL database (e.g., via psql or pgAdmin).
-- Do NOT use EF Core Migrations for this table; AssetsDbContext maps directly to it.

CREATE SCHEMA IF NOT EXISTS assets;

CREATE TABLE IF NOT EXISTS assets.asset_categories (
    id          uuid                     NOT NULL DEFAULT gen_random_uuid(),
    code        character varying(50)    NOT NULL,
    name        character varying(200)   NOT NULL,
    description character varying(1000)  NULL,
    is_active   boolean                  NOT NULL DEFAULT true,
    created_at  timestamp with time zone NOT NULL DEFAULT now(),
    updated_at  timestamp with time zone NULL,

    CONSTRAINT pk_asset_categories PRIMARY KEY (id),
    CONSTRAINT uq_asset_categories_code UNIQUE (code)
);

CREATE INDEX IF NOT EXISTS ix_asset_categories_is_active
    ON assets.asset_categories (is_active);

-- Optional sample seed data
INSERT INTO assets.asset_categories (code, name, description, is_active)
VALUES
    ('IT-HW', 'IT Hardware', 'Servers, laptops, networking equipment, and peripherals.', true),
    ('FACILITY', 'Facilities & Equipment', 'Office furniture, HVAC units, and physical infrastructure.', true),
    ('VEHICLE', 'Fleet Vehicles', 'Company-owned or leased transport vehicles.', true)
ON CONFLICT (code) DO NOTHING;
