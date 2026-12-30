<script setup lang="ts">
import { computed } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import Tabs from 'primevue/tabs'
import TabList from 'primevue/tablist'
import Tab from 'primevue/tab'
import TabPanels from 'primevue/tabpanels'
import TabPanel from 'primevue/tabpanel'
import ProfileTab from './settings/ProfileTab.vue'
import PreferencesTab from './settings/PreferencesTab.vue'
import SecurityTab from './settings/SecurityTab.vue'
import HouseholdTab from './settings/HouseholdTab.vue'
import CategoriesTab from './settings/CategoriesTab.vue'
import TagsTab from './settings/TagsTab.vue'

const route = useRoute()
const router = useRouter()
const tabs = ['profile', 'preferences', 'security', 'household', 'categories', 'tags'] as const

// The tab lives in the URL (/settings/household) so it can be linked to and survives a refresh.
const active = computed({
  get: () => (tabs.includes(route.params.tab as (typeof tabs)[number]) ? (route.params.tab as string) : 'profile'),
  set: (tab: string) => router.replace({ name: 'settings', params: { tab } }),
})
</script>

<template>
  <section>
    <h1 class="page-title">Settings</h1>
    <p class="page-subtitle">Your profile, your preferences, and your household.</p>

    <Tabs v-model:value="active" scrollable>
      <TabList>
        <Tab value="profile"><i class="pi pi-user" /> Profile</Tab>
        <Tab value="preferences"><i class="pi pi-sliders-h" /> Preferences</Tab>
        <Tab value="security"><i class="pi pi-lock" /> Security</Tab>
        <Tab value="household"><i class="pi pi-users" /> Household</Tab>
        <Tab value="categories"><i class="pi pi-tags" /> Categories</Tab>
        <Tab value="tags"><i class="pi pi-hashtag" /> Tags</Tab>
      </TabList>
      <TabPanels>
        <TabPanel value="profile"><ProfileTab /></TabPanel>
        <TabPanel value="preferences"><PreferencesTab /></TabPanel>
        <TabPanel value="security"><SecurityTab /></TabPanel>
        <TabPanel value="household"><HouseholdTab /></TabPanel>
        <TabPanel value="categories"><CategoriesTab /></TabPanel>
        <TabPanel value="tags"><TagsTab /></TabPanel>
      </TabPanels>
    </Tabs>
  </section>
</template>

<style scoped>
.p-tab i {
  margin-right: 0.375rem;
}
</style>
