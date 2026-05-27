-- =====================================================================
--  QualiTrack — Supabase / PostgreSQL schema (v2, single-user pivot)
--  Drop & recreate is safe — no live production data yet.
-- =====================================================================

create extension if not exists "pgcrypto";

-- Clean slate ----------------------------------------------------------
drop view  if exists v_daily_summary cascade;
drop table if exists images            cascade;  -- v1, no longer used
drop table if exists defects           cascade;
drop table if exists production_entries cascade;
drop table if exists parts             cascade;
drop table if exists projects          cascade;
drop table if exists defect_catalog    cascade;
drop table if exists defect_types      cascade;  -- v1 name
drop table if exists factories         cascade;

-- ---------------------------------------------------------------------
--  Tenancy (single row in single-user mode; kept for B2B path)
-- ---------------------------------------------------------------------
create table factories (
    id          uuid primary key default gen_random_uuid(),
    name        text not null unique,
    created_at  timestamptz not null default now()
);

insert into factories (name) values ('Default Factory');

-- ---------------------------------------------------------------------
--  Catalogs
-- ---------------------------------------------------------------------
create table projects (
    id          uuid primary key default gen_random_uuid(),
    code        text not null unique,        -- "V710 FW"
    name        text not null,               -- "V710 Frontwall"
    is_active   boolean not null default true,
    created_at  timestamptz not null default now()
);

create table parts (
    id              uuid primary key default gen_random_uuid(),
    project_id      uuid not null references projects(id) on delete cascade,
    reference_code  text not null,           -- "K-PZ31-V10037-AA"
    tag_no          text,
    part_no         text,
    part_name       text,
    is_active       boolean not null default true,
    created_at      timestamptz not null default now(),
    unique (project_id, reference_code)
);
create index ix_parts_project   on parts (project_id);
create index ix_parts_reference on parts (reference_code);

create table defect_catalog (
    id          uuid primary key default gen_random_uuid(),
    code        text not null unique,        -- "PUNTA_CATLAK"
    label       text not null,               -- "Punta çatlak"
    is_active   boolean not null default true
);

-- ---------------------------------------------------------------------
--  production_entries  (kept simple — single-user, no partitioning yet)
-- ---------------------------------------------------------------------
create table production_entries (
    id                   uuid primary key default gen_random_uuid(),
    factory_id           uuid not null references factories(id) on delete cascade,
    project_id           uuid not null references projects(id),
    part_id              uuid not null references parts(id),
    date                 timestamptz not null,
    week_no              smallint,
    shift                smallint not null check (shift in (1,2,3)),   -- 1=A 2=B 3=C
    ok_count             integer not null default 0 check (ok_count     >= 0),
    nok_count            integer not null default 0 check (nok_count    >= 0),
    rework_count         integer not null default 0 check (rework_count >= 0),
    operator_name        text,
    defect_description   text,
    notes                text,
    created_at           timestamptz not null default now()
);
create index ix_pe_date_shift     on production_entries (date desc, shift);
create index ix_pe_project_date   on production_entries (project_id, date desc);
create index ix_pe_part_date      on production_entries (part_id, date desc);

-- ---------------------------------------------------------------------
--  defects  (line items per entry; optional, multi-defect breakdown)
-- ---------------------------------------------------------------------
create table defects (
    id           uuid primary key default gen_random_uuid(),
    entry_id     uuid not null references production_entries(id) on delete cascade,
    defect_type  text not null,
    count        integer not null check (count > 0)
);
create index ix_defects_entry on defects (entry_id);

-- ---------------------------------------------------------------------
--  Daily summary view (drives the Excel report)
-- ---------------------------------------------------------------------
create or replace view v_daily_summary as
select
    date::date                                              as day,
    project_id,
    part_id,
    sum(ok_count + nok_count + rework_count)::bigint        as toplam,
    sum(ok_count)::bigint                                   as ok,
    sum(nok_count)::bigint                                  as nok,
    sum(rework_count)::bigint                               as rw,
    case when sum(ok_count + nok_count + rework_count) = 0 then 0
         else round(sum(ok_count)::numeric
                    / sum(ok_count + nok_count + rework_count), 4)
    end                                                     as ftt,
    case when sum(ok_count + nok_count + rework_count) = 0 then 0
         else round(sum(nok_count)::numeric
                    / sum(ok_count + nok_count + rework_count), 4)
    end                                                     as hata_freq,
    max(defect_description)                                 as defect_description
from production_entries
group by date::date, project_id, part_id;
