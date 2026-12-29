import { defineComponent } from 'vue';
import { getContacts, type Contact } from '@/services/content';

export default defineComponent({
  name: 'AboutPage',
  metaInfo: {
    title: 'About Me',
  },
  data() {
    const contacts : Contact[] = [];
    return {
      contacts,
      isLoading: false,
    };
  },
  mounted(): void {
    this.isLoading = true;
    getContacts()
      .then((result) => {
        this.contacts = result;
      })
      .catch((err: Error) => {
        console.error(err);
      })
      .finally(() => {
        this.isLoading = false;
      });
  }
});