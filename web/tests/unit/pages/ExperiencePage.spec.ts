import { expect, describe, it, vi, beforeEach } from 'vitest';
import { flushPromises, shallowMount } from '@vue/test-utils';
import { getExperiences, getEducations, getResearches } from '@/services/content';
import ExperiencePage from '@/views/ExperiencePage.vue';

vi.mock('@/services/content', () => ({
  getExperiences: vi.fn(),
  getEducations: vi.fn(),
  getResearches: vi.fn(),
}));

const stubs = ['router-link', 'router-view', 'o-loading', 'o-table', 'o-table-column', 'o-icon', 'o-button'];

describe('ExperiencePage.vue', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('loads experience, education, and research data and formats dates', async () => {
    vi.mocked(getExperiences).mockResolvedValue([{ id: '1', job: 'Work' }] as never);
    vi.mocked(getEducations).mockResolvedValue([{ id: '2', degree: 'Edu' }] as never);
    vi.mocked(getResearches).mockResolvedValue([{ id: '3', title: 'Research' }] as never);
    const wrapper = shallowMount(ExperiencePage, { global: { stubs } });
    await flushPromises();
    expect(wrapper.vm.workData).toEqual([{ id: '1', job: 'Work' }]);
    expect(wrapper.vm.eduData).toEqual([{ id: '2', degree: 'Edu' }]);
    expect(wrapper.vm.researchData).toEqual([{ id: '3', title: 'Research' }]);
    expect(wrapper.vm.showMonthYearOnly('2024-01-01')).toBe('January 2024');
    expect(wrapper.vm.showAgo('2024-01-01', '2024-02-01')).toContain('month');
    expect(wrapper.vm.getDomain('https://example.com/path')).toBe('example.com');
  });

  it('renders the other datasets when one fails', async () => {
    vi.mocked(getExperiences).mockRejectedValue(new Error('boom'));
    vi.mocked(getEducations).mockResolvedValue([{ id: '2', degree: 'Edu' }] as never);
    vi.mocked(getResearches).mockResolvedValue([{ id: '3', title: 'Research' }] as never);
    const wrapper = shallowMount(ExperiencePage, { global: { stubs } });
    await flushPromises();
    expect(wrapper.vm.workData).toEqual([]);
    expect(wrapper.vm.eduData).toEqual([{ id: '2', degree: 'Edu' }]);
    expect(wrapper.vm.researchData).toEqual([{ id: '3', title: 'Research' }]);
    expect(wrapper.vm.isLoading).toBe(false);
  });
});
