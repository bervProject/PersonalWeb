import { getCertifications, type Certification } from '@/services/content';
import { defineComponent } from 'vue';
export default defineComponent({
  name: 'CertificationPage',
  metaInfo: {
    title: 'Certification List'
  },
  data() {
    return {
      certifications: [] as Certification[],
      isLoading: false,
    };
  },
  mounted(): void {
    this.isLoading = true;
    const certPromise = getCertifications();
    Promise.allSettled([certPromise]).then((result) => {
      const certData = result[0];
      
      if (certData.status === 'fulfilled') {
        this.certifications = certData.value;
      }
    }).finally(() => {
      this.isLoading = false;
    })
  } 
});
