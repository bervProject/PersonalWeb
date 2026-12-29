-- Row Level Security: public read, no public write.
-- Writes happen only through the admin with the service-role key, which bypasses RLS.

alter table public.announcements enable row level security;
alter table public.blogs enable row level security;
alter table public.certifications enable row level security;
alter table public.contacts enable row level security;
alter table public.educations enable row level security;
alter table public.experiences enable row level security;
alter table public.researches enable row level security;

create policy public_read on public.announcements for select to anon, authenticated using (true);
create policy public_read on public.blogs for select to anon, authenticated using (true);
create policy public_read on public.certifications for select to anon, authenticated using (true);
create policy public_read on public.contacts for select to anon, authenticated using (true);
create policy public_read on public.educations for select to anon, authenticated using (true);
create policy public_read on public.experiences for select to anon, authenticated using (true);
create policy public_read on public.researches for select to anon, authenticated using (true);

-- Defense in depth: also remove write privileges from the public roles.
revoke insert, update, delete, truncate on
  public.announcements, public.blogs, public.certifications, public.contacts,
  public.educations, public.experiences, public.researches
from anon, authenticated;
