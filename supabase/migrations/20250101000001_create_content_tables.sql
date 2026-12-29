-- Content tables. Columns are inferred from the Vue site's use of the Back4App classes.
-- Extra Parse fields found by the Migrator `schema` command go into a follow-up migration.

create table public.announcements (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  main text not null,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table public.blogs (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  title text not null,
  link text not null,
  description text,
  icon text,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table public.certifications (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  name text not null,
  achieved_date timestamptz,
  expiration timestamptz,
  link text,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table public.contacts (
  id uuid primary key default gen_random_uuid(),
  legacy_object_id text unique,
  title text not null,
  address text not null,
  icon text,
  created_at timestamptz not null default now(),
  updated_at timestamptz not null default now()
);

create table public.educations (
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

create table public.experiences (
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

create table public.researches (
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
create trigger set_updated_at before update on public.announcements
  for each row execute function public.set_updated_at();
create trigger set_updated_at before update on public.blogs
  for each row execute function public.set_updated_at();
create trigger set_updated_at before update on public.certifications
  for each row execute function public.set_updated_at();
create trigger set_updated_at before update on public.contacts
  for each row execute function public.set_updated_at();
create trigger set_updated_at before update on public.educations
  for each row execute function public.set_updated_at();
create trigger set_updated_at before update on public.experiences
  for each row execute function public.set_updated_at();
create trigger set_updated_at before update on public.researches
  for each row execute function public.set_updated_at();
