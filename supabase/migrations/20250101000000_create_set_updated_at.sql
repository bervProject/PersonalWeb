-- All content objects live in the `api` schema. The `public` schema is intentionally unused.
-- `api` must be listed under Exposed schemas in the Supabase dashboard (Settings > API).
create schema if not exists api;

grant usage on schema api to anon, authenticated, service_role;

-- Tables created later by the migration role get full access for service_role.
-- anon and authenticated get nothing by default; each table grants select explicitly.
alter default privileges in schema api grant all on tables to service_role;
alter default privileges in schema api grant all on sequences to service_role;
alter default privileges in schema api grant execute on functions to service_role;

-- Shared trigger function that keeps updated_at current on every update.
create or replace function api.set_updated_at()
returns trigger
language plpgsql
set search_path = ''
as $$
begin
  new.updated_at = now();
  return new;
end;
$$;
