import { supabase } from './supabase';

export interface Announcement {
  id: string;
  main: string;
}

export interface Blog {
  id: string;
  title: string;
  link: string;
  description: string | null;
  icon: string | null;
}

export interface Certification {
  id: string;
  Name: string;
  AchievedDate: string | null;
  Expiration: string | null;
  Link: string | null;
}

export interface Contact {
  id: string;
  title: string;
  address: string;
  icon: string | null;
}

export interface Education {
  id: string;
  degree: string;
  institution: string | null;
  location: string | null;
  date: string | null;
  description: string | null;
  departmentLink: string | null;
  startDate: string | null;
}

export interface Experience {
  id: string;
  job: string;
  department: string;
  departmentLink: string | null;
  description: string | null;
  startDate: string;
  endDate: string | null;
}

export interface Research {
  id: string;
  title: string;
  abstract: string | null;
  paper: string | null;
  publishData: string | null;
}

/** Throws on a Supabase error so callers can use Promise.allSettled. */
function unwrap<T>(result: { data: unknown; error: { message: string } | null }): T[] {
  if (result.error) {
    throw new Error(result.error.message);
  }
  return (result.data ?? []) as T[];
}

export async function getAnnouncements(): Promise<Announcement[]> {
  return unwrap(await supabase.from('announcements').select('id, main'));
}

export async function getBlogs(): Promise<Blog[]> {
  return unwrap(await supabase.from('blogs').select('id, title, link, description, icon'));
}

export async function getCertifications(): Promise<Certification[]> {
  return unwrap(
    await supabase
      .from('certifications')
      .select('id, Name:name, AchievedDate:achieved_date, Expiration:expiration, Link:link')
      .order('expiration', { ascending: false, nullsFirst: false })
      .order('achieved_date', { ascending: false }),
  );
}

export async function getContacts(): Promise<Contact[]> {
  return unwrap(await supabase.from('contacts').select('id, title, address, icon'));
}

export async function getEducations(): Promise<Education[]> {
  return unwrap(
    await supabase
      .from('educations')
      .select(
        'id, degree, institution, location, date:date_label, description, departmentLink:department_link, startDate:start_date',
      )
      .order('start_date', { ascending: false }),
  );
}

export async function getExperiences(): Promise<Experience[]> {
  return unwrap(
    await supabase
      .from('experiences')
      .select(
        'id, job, department, departmentLink:department_link, description, startDate:start_date, endDate:end_date',
      )
      .order('start_date', { ascending: false }),
  );
}

export async function getResearches(): Promise<Research[]> {
  return unwrap(
    await supabase
      .from('researches')
      .select('id, title, abstract:abstract_url, paper:paper_url, publishData:published_label'),
  );
}
