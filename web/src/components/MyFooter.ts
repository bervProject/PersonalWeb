import { defineComponent } from 'vue';
import { useThemeStore } from '@/stores/theme';
import { storeToRefs } from 'pinia';
import packageJson from '../../package.json';
import { getContacts, type Contact } from '@/services/content';

export default defineComponent({
  name: 'MyFooter',
  setup() {
    const themeStore = useThemeStore();
    const { isDark } = storeToRefs(themeStore);
    
    return {
      isDark
    };
  },
  data() {
    return {
      version: packageJson.version,
      contacts: [] as Contact[],
      isLoadingContacts: false,
    };
  },
  mounted() {
    this.isLoadingContacts = true;
    getContacts().then(result => {
      this.contacts = result;
    }).catch(err => {
      console.error(err);
    }).finally(() => {
      this.isLoadingContacts = false;
    })
  },
});
