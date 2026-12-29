-- Row Level Security: public read, no public write.
-- Writes happen only through the admin with the service-role key, which bypasses RLS.

alter table api.announcements enable row level security;
alter table api.blogs enable row level security;
alter table api.certifications enable row level security;
alter table api.contacts enable row level security;
alter table api.educations enable row level security;
alter table api.experiences enable row level security;
alter table api.researches enable row level security;

create policy public_read on api.announcements for select to anon, authenticated using (true);
create policy public_read on api.blogs for select to anon, authenticated using (true);
create policy public_read on api.certifications for select to anon, authenticated using (true);
create policy public_read on api.contacts for select to anon, authenticated using (true);
create policy public_read on api.educations for select to anon, authenticated using (true);
create policy public_read on api.experiences for select to anon, authenticated using (true);
create policy public_read on api.researches for select to anon, authenticated using (true);

-- Defense in depth: also remove write privileges from the public roles.
revoke insert, update, delete, truncate on
  api.announcements, api.blogs, api.certifications, api.contacts,
  api.educations, api.experiences, api.researches
from anon, authenticated;

-- Public roles may read, nothing else. service_role gets full access (it bypasses RLS).
grant select on
  api.announcements, api.blogs, api.certifications, api.contacts,
  api.educations, api.experiences, api.researches
to anon, authenticated;

grant all on
  api.announcements, api.blogs, api.certifications, api.contacts,
  api.educations, api.experiences, api.researches
to service_role;
