import { expect, describe, it, vi, beforeEach } from 'vitest';
import { flushPromises, shallowMount } from '@vue/test-utils';
import { getBlogs } from '@/services/content';
import BlogPage from '@/views/BlogPage.vue';

vi.mock('@/services/content', () => ({
  getBlogs: vi.fn(),
}));

const stubs = ['router-link', 'router-view', 'o-table', 'o-table-column', 'o-icon'];

describe('BlogPage.vue', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('loads blog entries and clears loading state', async () => {
    vi.mocked(getBlogs).mockResolvedValue([{ id: '1', title: 'Blog' }] as never);
    const wrapper = shallowMount(BlogPage, { global: { stubs } });
    expect(getBlogs).toHaveBeenCalled();
    await flushPromises();
    expect(wrapper.vm.blogs).toEqual([{ id: '1', title: 'Blog' }]);
    expect(wrapper.vm.isLoading).toBe(false);
  });

  it('handles request failures without crashing', async () => {
    vi.mocked(getBlogs).mockRejectedValue(new Error('boom'));
    const consoleErrorSpy = vi.spyOn(console, 'error').mockImplementation(() => {});
    shallowMount(BlogPage, { global: { stubs } });
    await flushPromises();
    expect(consoleErrorSpy).toHaveBeenCalled();
  });
});
