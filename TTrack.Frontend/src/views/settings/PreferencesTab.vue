<script setup lang="ts">
import { ref, watch } from 'vue'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import SelectButton from 'primevue/selectbutton'
import Message from 'primevue/message'
import DualDate from '@/components/DualDate.vue'
import { usePreferencesStore } from '@/stores/preferences'
import { useForm } from '@/composables/useForm'
import type { UserSettings } from '@/api/types'

const prefs = usePreferencesStore()
const toast = useToast()
const { message, saving, submit } = useForm()
const form = ref<UserSettings>({ ...prefs.settings })
watch(() => prefs.settings, (s) => (form.value = { ...s }))

const calendarOptions = [
  { label: 'AD + BS', value: 'Both' },
  { label: 'AD', value: 'AD' },
  { label: 'BS', value: 'BS' },
]
const themeOptions = [
  { label: 'System', value: 'System' },
  { label: 'Light', value: 'Light' },
  { label: 'Dark', value: 'Dark' },
]
const scopeOptions = [
  { label: 'Household', value: 'Household' },
  { label: 'Just me', value: 'Me' },
]

async function save() {
  if (await submit(() => prefs.save(form.value))) toast.add({ severity: 'success', summary: 'Preferences saved', life: 2500 })
}
</script>

<template>
  <form class="panel" novalidate @submit.prevent="save">
    <Message v-if="message" severity="error" class="mb">{{ message }}</Message>

    <div class="field">
      <label>Dates</label>
      <SelectButton v-model="form.calendarDisplay" :options="calendarOptions" option-label="label" option-value="value" :allow-empty="false" />
      <small class="field-hint">Today looks like: <DualDate :date="new Date()" :display="form.calendarDisplay" inline /></small>
    </div>

    <div class="field">
      <label>Theme</label>
      <SelectButton v-model="form.theme" :options="themeOptions" option-label="label" option-value="value" :allow-empty="false" />
    </div>

    <div class="field">
      <label>Reports show by default</label>
      <SelectButton v-model="form.defaultReportScope" :options="scopeOptions" option-label="label" option-value="value" :allow-empty="false" />
      <small class="field-hint">"Household" = shared accounts plus your private ones. "Just me" = only accounts you own.</small>
    </div>

    <Button type="submit" label="Save" :loading="saving" :disabled="saving" />
  </form>
</template>

<style scoped>
.panel {
  max-width: 32rem;
  padding-top: 0.5rem;
}

.mb {
  margin-bottom: 1rem;
}
</style>
