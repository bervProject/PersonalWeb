import moment from 'moment';
import {
  getExperiences,
  getEducations,
  getResearches,
  type Experience,
  type Education,
  type Research,
} from '@/services/content';
import { defineComponent } from 'vue';

export default defineComponent({
  name: 'ExperiencePage',
  metaInfo: {
    title: 'Experiences'
  },
  data() : {
    isOpen: number,
    isOpen1: number,
    isLoading: boolean,
    workData: Experience[],
    eduData: Education[],
    researchData: Research[]
  } {
    return {
      isOpen: 0,
      isOpen1: 0,
      isLoading: false,
      workData: [],
      eduData: [],
      researchData: [],
    }
  },
  mounted(): void {
    this.isLoading = true;
    const experiencePromise = getExperiences();
    const eduPromise = getEducations();
    const researchPromise = getResearches();
    Promise.allSettled([experiencePromise, eduPromise, researchPromise]).then((result) => {
      const experienceData = result[0];
      if (experienceData.status === 'fulfilled') {
        this.workData = experienceData.value;
      }
      const eduData = result[1];
      if (eduData.status === 'fulfilled') {
        this.eduData = eduData.value;
      }
      const researchData = result[2];
      if (researchData.status === 'fulfilled') {
        this.researchData = researchData.value;
      }
    }).finally(() => {
      this.isLoading = false;
    })
  },
  methods: {
    getDomain(link: string): string {
      const urlData = new URL(link);
      return urlData.hostname;
    },
    showMonthYearOnly(date: string): string {
      return moment(date).format('MMMM YYYY');
    },
    showAgo(startDate: string, endDate: string | undefined): string {
      return moment(startDate).from(endDate ? endDate : new Date(), true);
    },
  }
});
