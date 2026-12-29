-- Content tables. Columns are inferred from the Vue site's use of the Back4App classes.
-- Extra Parse fields found by the Migrator `schema` command go into a follow-up migration.

create table api.announcements (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  main text not null,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table api.blogs (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  title text not null,
  link text not null,
  description text,
  icon text,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table api.certifications (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  name text not null,
  achieved_date timestamptz,
  expiration timestamptz,
  link text,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table api.contacts (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  title text not null,
  address text not null,
  icon text,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table api.educations (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  degree text not null,
  institution text,
  location text,
  date_label text,
  description text,
  department_link text,
  start_date timestamptz,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table api.experiences (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  job text not null,
  department text not null,
  department_link text,
  description text,
  start_date timestamptz not null,
  end_date timestamptz,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table api.researches (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  title text not null,
  abstract_url text,
  paper_url text,
  published_label text,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

-- Keep updated_at current on every update.
create trigger set_updated_at before update on api.announcements
  for each row execute function api.set_updated_at();
create trigger set_updated_at before update on api.blogs
  for each row execute function api.set_updated_at();
create trigger set_updated_at before update on api.certifications
  for each row execute function api.set_updated_at();
create trigger set_updated_at before update on api.contacts
  for each row execute function api.set_updated_at();
create trigger set_updated_at before update on api.educations
  for each row execute function api.set_updated_at();
create trigger set_updated_at before update on api.experiences
  for each row execute function api.set_updated_at();
create trigger set_updated_at before update on api.researches
  for each row execute function api.set_updated_at();
