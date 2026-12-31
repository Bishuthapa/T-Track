<script setup lang="ts">
import CategoryMark from './CategoryMark.vue'
import MoneyText from './MoneyText.vue'
import type { CategorySlice } from '@/utils/reports'

/** A ranked list with a bar for each share. Numbers are in the list itself, so it reads without the bars. */
defineProps<{
  slices: CategorySlice[]
  total: number
  currency: string
  /** Last period's total per top-level category, to show the change. */
  previous?: Map<number, number>
  detailed?: boolean
}>()

const share = (part: number, total: number) => (total > 0 ? Math.round((part / total) * 100) : 0)

function change(now: number, before: number | undefined): string {
  if (!before) return 'new'
  const percent = Math.round(((now - before) / before) * 100)
  return percent === 0 ? 'same' : `${percent > 0 ? '+' : ''}${percent}%`
}
</script>

<template>
  <ul class="bars">
    <li v-for="s in slices" :key="s.id">
      <div class="row">
        <span class="name"><CategoryMark :color="s.color" :icon="s.icon" /> {{ s.name }}</span>
        <span class="muted">{{ share(s.total, total) }}%</span>
        <span v-if="previous" class="muted change" title="Compared with the month before">{{ change(s.total, previous.get(s.id)) }}</span>
        <MoneyText :amount="s.total" :currency="currency" />
      </div>
      <div class="track" aria-hidden="true"><div class="fill" :style="{ width: `${share(s.total, total)}%` }" /></div>
      <ul v-if="detailed && s.children.length" class="children">
        <li v-for="c in s.children" :key="c.id" class="row muted">
          <span class="name">{{ c.name }}</span>
          <MoneyText :amount="c.total" :currency="currency" />
        </li>
      </ul>
    </li>
  </ul>
</template>

<style scoped>
.bars,
.children {
  list-style: none;
  margin: 0;
  padding: 0;
}

.bars > li {
  padding: 0.5rem 0;
}

.row {
  display: flex;
  gap: 0.75rem;
  align-items: baseline;
}

.name {
  flex: 1;
  min-width: 0;
  overflow-wrap: anywhere;
}

.change {
  min-width: 3.5rem;
  text-align: right;
}

.track {
  height: 0.375rem;
  margin-top: 0.25rem;
  border-radius: 1rem;
  background: var(--p-content-border-color);
}

.fill {
  height: 100%;
  border-radius: 1rem;
  background: var(--p-primary-color);
}

.children {
  padding: 0.25rem 0 0 1rem;
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}
</style>
