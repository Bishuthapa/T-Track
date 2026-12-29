<script setup lang="ts">
import { computed, ref } from 'vue'
import MoneyText from './MoneyText.vue'
import { ringPath } from '@/utils/charts'
import { formatMoney } from '@/utils/money'
import { addMoney, type CategorySlice } from '@/utils/reports'

/** The five largest categories and everything else as a ring. The list beside it is its legend and its table. */
const props = defineProps<{ slices: CategorySlice[]; total: number; currency: string }>()

const parts = computed(() => {
  const top = props.slices.slice(0, 5).map((s, i) => ({ name: s.name, total: s.total, slot: String(i + 1) }))
  const rest = addMoney([props.total, ...top.map((s) => -s.total)])
  if (rest > 0) top.push({ name: 'Everything else', total: rest, slot: 'rest' })
  let start = 0
  return top.map((p) => {
    const share = props.total > 0 ? p.total / props.total : 0
    const part = { ...p, percent: Math.round(share * 100), path: ringPath(start, start + share) }
    start += share
    return part
  })
})

const active = ref<string | null>(null)
const shown = computed(() => parts.value.find((p) => p.slot === active.value))
</script>

<template>
  <div class="doughnut">
    <figure>
      <svg viewBox="0 0 100 100" role="img" aria-label="Spending by category, listed beside the chart">
        <path
          v-for="p in parts" :key="p.slot" :d="p.path" :class="['slice', `slot-${p.slot}`, { faded: active && active !== p.slot }]"
          @pointerenter="active = p.slot" @pointerleave="active = null"
        >
          <title>{{ p.name }}: {{ formatMoney(p.total, currency) }} ({{ p.percent }}%)</title>
        </path>
      </svg>
      <figcaption>
        <span class="muted">{{ shown?.name ?? 'Spent' }}</span>
        <strong>{{ shown ? `${shown.percent}%` : formatMoney(total, currency) }}</strong>
      </figcaption>
    </figure>
    <ul>
      <li v-for="p in parts" :key="p.slot" :class="{ faded: active && active !== p.slot }" @pointerenter="active = p.slot" @pointerleave="active = null">
        <span :class="['key', `slot-${p.slot}`]" aria-hidden="true" />
        <span class="name">{{ p.name }}</span>
        <span class="muted">{{ p.percent }}%</span>
        <MoneyText :amount="p.total" :currency="currency" />
      </li>
    </ul>
  </div>
</template>

<style scoped>
.doughnut {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 1rem;
}

figure {
  position: relative;
  width: 11rem;
  margin: 0 auto;
}

figcaption {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 0 2rem;
  text-align: center;
  font-size: 0.8125rem;
  pointer-events: none;
}

.slice {
  stroke: var(--p-content-background);
  stroke-width: 1.2;
}

.slot-1 { --mark: #257de0; }
.slot-2 { --mark: #f47230; }
.slot-3 { --mark: #00b894; }
.slot-4 { --mark: #f2a600; }
.slot-5 { --mark: #ee7fac; }
.slot-rest { --mark: #9c9c9c; }
:global(.app-dark .slot-1) { --mark: #338ced; }
:global(.app-dark .slot-2) { --mark: #e76624; }
:global(.app-dark .slot-3) { --mark: #00a888; }
:global(.app-dark .slot-4) { --mark: #d28e05; }
:global(.app-dark .slot-5) { --mark: #e24d8b; }
:global(.app-dark .slot-rest) { --mark: #666666; }

path {
  fill: var(--mark);
}

.key {
  flex: none;
  width: 0.625rem;
  height: 0.625rem;
  border-radius: 0.125rem;
  background: var(--mark);
}

ul {
  flex: 1 1 14rem;
  list-style: none;
  margin: 0;
  padding: 0;
}

li {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.25rem 0;
}

.name {
  flex: 1;
  min-width: 0;
  overflow-wrap: anywhere;
}

.faded {
  opacity: 0.45;
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}
</style>
