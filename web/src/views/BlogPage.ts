import { getBlogs, type Blog } from '@/services/content';
import DevToPost from '@/components/DevToPost.vue';
import { defineComponent } from 'vue';

export default defineComponent({
  name: 'BlogPage',
  metaInfo: {
    title: 'My Blogs'
  },
  components: {
    DevToPost,
  },
  data() {
    return {

      blogs: [] as Blog[],
      isLoading: false,
    };
  },
  mounted(): void {
    this.isLoading = true;
    getBlogs().then(result => {
      this.blogs = result;
    }).catch(err => {
      console.error(err);
    }).finally(() => {
      this.isLoading = false;
    })
  }
});