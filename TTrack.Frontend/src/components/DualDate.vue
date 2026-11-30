<script setup lang="ts">
import { computed } from 'vue'
import { formatBs, toBs } from '@/utils/bikramSambat'
import { usePreferencesStore } from '@/stores/preferences'
import type { CalendarDisplay } from '@/api/types'

/** A date shown in AD, BS, or both, per the person's preference (UI-UX-GUIDE principle 3). Display only. */
const props = defineProps<{
  /** ISO date "YYYY-MM-DD" (or a full ISO timestamp — only the date part is used) or a Date. */
  date: string | Date
  /** Override the person's preference. */
  display?: CalendarDisplay
  /** One line instead of two. */
  inline?: boolean
}>()

const prefs = usePreferencesStore()
const mode = computed(() => props.display ?? prefs.settings.calendarDisplay)

const adText = computed(() => {
  const d = typeof props.date === 'string' ? new Date(`${props.date.slice(0, 10)}T00:00:00`) : props.date
  return d.toLocaleDateString('en-GB', { day: 'numeric', month: 'short', year: 'numeric' })
})

const bsText = computed(() => {
  const bs = toBs(props.date)
  return bs ? formatBs(bs) : ''
})

const primary = computed(() => (mode.value === 'BS' && bsText.value ? bsText.value : adText.value))
const secondary = computed(() => (mode.value === 'Both' ? bsText.value : ''))
</script>

<template>
  <span class="dual-date" :class="{ inline }">
    <span class="primary">{{ primary }}</span>
    <span v-if="secondary" class="secondary">{{ secondary }}</span>
  </span>
</template>

<style scoped>
.dual-date {
  display: inline-flex;
  flex-direction: column;
  line-height: 1.25;
}

.dual-date.inline {
  flex-direction: row;
  gap: 0.5rem;
  align-items: baseline;
}

.secondary {
  font-size: 0.8em;
  color: var(--p-text-muted-color);
}
</style>
