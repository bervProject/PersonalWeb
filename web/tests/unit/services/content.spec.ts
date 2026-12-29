import { expect, describe, it, vi, beforeEach } from 'vitest';

const { calls, state } = vi.hoisted(() => ({
  calls: [] as Array<{ table: string; select?: string; order: Array<[string, unknown]> }>,
  state: { result: { data: [] as unknown, error: null as { message: string } | null } },
}));

vi.mock('@/services/supabase', () => {
  const from = (table: string) => {
    const call = { table, order: [] as Array<[string, unknown]> } as (typeof calls)[number];
    calls.push(call);
    const builder: Record<string, unknown> = {
      select: (cols: string) => {
        call.select = cols;
        return builder;
      },
      order: (col: string, opts: unknown) => {
        call.order.push([col, opts]);
        return builder;
      },
      then: (resolve: (v: unknown) => unknown) => resolve(state.result),
    };
    return builder;
  };
  return { supabase: { from } };
});

import { getCertifications, getEducations, getExperiences, getBlogs } from '@/services/content';

describe('content service', () => {
  beforeEach(() => {
    calls.length = 0;
    state.result = { data: [], error: null };
  });

  it('orders experiences by start_date descending', async () => {
    await getExperiences();
    expect(calls[0].table).toBe('experiences');
    expect(calls[0].order).toEqual([['start_date', { ascending: false }]]);
    expect(calls[0].select).toContain('startDate:start_date');
  });

  it('orders educations by start_date descending', async () => {
    await getEducations();
    expect(calls[0].table).toBe('educations');
    expect(calls[0].order).toEqual([['start_date', { ascending: false }]]);
  });

  it('orders certifications by expiration then achieved_date descending', async () => {
    await getCertifications();
    expect(calls[0].table).toBe('certifications');
    expect(calls[0].order).toEqual([
      ['expiration', { ascending: false, nullsFirst: false }],
      ['achieved_date', { ascending: false }],
    ]);
  });

  it('returns rows and treats null data as empty', async () => {
    state.result = { data: [{ id: '1', title: 'a' }], error: null };
    expect(await getBlogs()).toEqual([{ id: '1', title: 'a' }]);
    state.result = { data: null, error: null };
    expect(await getBlogs()).toEqual([]);
  });

  it('throws on a Supabase error', async () => {
    state.result = { data: null, error: { message: 'denied' } };
    await expect(getBlogs()).rejects.toThrow('denied');
  });
});
