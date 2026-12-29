-- RLS verification for the seven content tables.
-- Run after all migrations are applied, as a superuser, on a database where the
-- Supabase roles `anon` and `authenticated` exist (see run-rls-tests.ps1).
-- Any failed check raises an exception, so run psql with ON_ERROR_STOP=1.

begin;

-- Test fixtures: one valid insert statement per table, plus one seed row each.
create temp table rls_cases (tbl text primary key, insert_sql text not null);
insert into rls_cases values
  ('announcements',  'insert into public.announcements (main) values (''x'')'),
  ('blogs',          'insert into public.blogs (title, link) values (''x'', ''https://example.com'')'),
  ('certifications', 'insert into public.certifications (name) values (''x'')'),
  ('contacts',       'insert into public.contacts (title, address) values (''x'', ''y'')'),
  ('educations',     'insert into public.educations (degree) values (''x'')'),
  ('experiences',    'insert into public.experiences (job, department, start_date) values (''x'', ''y'', now())'),
  ('researches',     'insert into public.researches (title) values (''x'')');
grant select on rls_cases to anon, authenticated;

do $$
declare r record;
begin
  for r in select tbl, insert_sql from rls_cases loop
    execute r.insert_sql;
  end loop;
end $$;

-- Structural checks: RLS enabled and a public_read select policy on every table.
do $$
declare r record;
begin
  for r in select tbl from rls_cases loop
    if not (select relrowsecurity from pg_class
            where oid = format('public.%I', r.tbl)::regclass) then
      raise exception 'RLS is not enabled on %', r.tbl;
    end if;
    if not exists (select 1 from pg_policies
                   where schemaname = 'public' and tablename = r.tbl
                     and policyname = 'public_read' and cmd = 'SELECT') then
      raise exception 'public_read select policy missing on %', r.tbl;
    end if;
    if exists (select 1 from pg_policies
               where schemaname = 'public' and tablename = r.tbl and cmd <> 'SELECT') then
      raise exception 'unexpected write policy on %', r.tbl;
    end if;
  end loop;
end $$;

-- Behavioral checks. Phase 1 runs with the privileges the migrations leave in place.
-- Phase 2 re-grants write privileges, so RLS alone must still block writes.
create function pg_temp.check_role(p_role text, p_phase text) returns void
language plpgsql as $$
declare
  r record;
  n bigint;
begin
  for r in select tbl, insert_sql from rls_cases order by tbl loop
    -- select succeeds and sees the seeded row
    execute format('select count(*) from public.%I', r.tbl) into n;
    if n < 1 then
      raise exception '[%/%] select on % returned no rows', p_role, p_phase, r.tbl;
    end if;

    -- insert must fail
    begin
      execute r.insert_sql;
      raise exception '[%/%] insert on % unexpectedly succeeded', p_role, p_phase, r.tbl;
    exception when insufficient_privilege then
      null; -- expected (42501): missing privilege or RLS violation
    end;

    -- update must fail or affect zero rows
    begin
      execute format('update public.%I set legacy_object_id = ''hacked''', r.tbl);
      get diagnostics n = row_count;
      if n <> 0 then
        raise exception '[%/%] update on % changed % rows', p_role, p_phase, r.tbl, n;
      end if;
    exception when insufficient_privilege then
      null;
    end;

    -- delete must fail or affect zero rows
    begin
      execute format('delete from public.%I', r.tbl);
      get diagnostics n = row_count;
      if n <> 0 then
        raise exception '[%/%] delete on % removed % rows', p_role, p_phase, r.tbl, n;
      end if;
    exception when insufficient_privilege then
      null;
    end;
  end loop;
end $$;
grant execute on function pg_temp.check_role(text, text) to public;

-- Phase 1: privileges as left by the migrations.
set local role anon;
select pg_temp.check_role('anon', 'migrated');
reset role;
set local role authenticated;
select pg_temp.check_role('authenticated', 'migrated');
reset role;

-- Phase 2: grant write privileges back (as Supabase defaults do) and rely on RLS only.
grant insert, update, delete on
  public.announcements, public.blogs, public.certifications, public.contacts,
  public.educations, public.experiences, public.researches
to anon, authenticated;

set local role anon;
select pg_temp.check_role('anon', 'rls-only');
reset role;
set local role authenticated;
select pg_temp.check_role('authenticated', 'rls-only');
reset role;

rollback;

\echo RLS verification passed
