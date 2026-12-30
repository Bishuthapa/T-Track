<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { niceMax } from '@/utils/charts'
import { formatMoney } from '@/utils/money'

/** Spending per day: this month as a solid line up to today, the month before dashed. */
const props = defineProps<{ current: number[]; previous: number[]; currency: string }>()

const HEIGHT = 180
const PAD = { top: 8, right: 8, bottom: 20, left: 56 }
const box = ref<HTMLElement | null>(null)
const width = ref(600)

let observer: ResizeObserver | undefined
watch(box, (el) => {
  observer?.disconnect()
  if (!el || typeof ResizeObserver === 'undefined') return
  observer = new ResizeObserver(([entry]) => (width.value = Math.max(entry!.contentRect.width, 200)))
  observer.observe(el)
})
onBeforeUnmount(() => observer?.disconnect())

const days = computed(() => Math.max(props.current.length, props.previous.length, 2))
const max = computed(() => niceMax(Math.max(0, ...props.current, ...props.previous)))
const x = (i: number) => PAD.left + (i / (days.value - 1)) * (width.value - PAD.left - PAD.right)
const y = (v: number) => PAD.top + (1 - v / max.value) * (HEIGHT - PAD.top - PAD.bottom)
const line = (values: number[]) => values.map((v, i) => `${i ? 'L' : 'M'} ${x(i).toFixed(1)} ${y(v).toFixed(1)}`).join(' ')
const ticks = computed(() => [0, max.value / 2, max.value])
const dayMarks = computed(() => [1, 8, 15, 22, days.value].filter((d, i, all) => all.indexOf(d) === i))
const short = (v: number) => new Intl.NumberFormat('en-IN', { notation: 'compact', maximumFractionDigits: 1 }).format(v)

// Crosshair: nearest day under the pointer, or moved with the arrow keys.
const at = ref<number | null>(null)
function point(event: PointerEvent) {
  const left = (event.currentTarget as SVGElement).getBoundingClientRect().left
  const share = (event.clientX - left - PAD.left) / (width.value - PAD.left - PAD.right)
  at.value = Math.min(days.value - 1, Math.max(0, Math.round(share * (days.value - 1))))
}
function step(by: number) {
  at.value = Math.min(days.value - 1, Math.max(0, (at.value ?? props.current.length - 1) + by))
}
const money = (v: number | undefined) => (v === undefined ? '—' : formatMoney(v, props.currency))
</script>

<template>
  <div ref="box" class="daily">
    <div class="legend muted">
      <span><i class="key now" /> This month</span>
      <span><i class="key before" /> Last month</span>
    </div>
    <svg
      :width="width" :height="HEIGHT" tabindex="0" role="img" aria-label="Spending per day, this month and last month. Arrow keys read each day."
      @pointermove="point" @pointerleave="at = null" @blur="at = null" @keydown.left.prevent="step(-1)" @keydown.right.prevent="step(1)"
    >
      <g v-for="t in ticks" :key="t">
        <line class="grid" :x1="PAD.left" :x2="width - PAD.right" :y1="y(t)" :y2="y(t)" />
        <text :x="PAD.left - 6" :y="y(t) + 4" text-anchor="end">{{ short(t) }}</text>
      </g>
      <text v-for="d in dayMarks" :key="d" :x="x(d - 1)" :y="HEIGHT - 4" :text-anchor="d === days ? 'end' : 'middle'">{{ d }}</text>
      <path class="series before" :d="line(previous)" />
      <path class="series now" :d="line(current)" />
      <circle v-if="current.length" class="dot" :cx="x(current.length - 1)" :cy="y(current.at(-1)!)" r="4" />
      <line v-if="at !== null" class="cross" :x1="x(at)" :x2="x(at)" :y1="PAD.top" :y2="HEIGHT - PAD.bottom" />
    </svg>
    <p class="readout muted" aria-live="polite">
      <template v-if="at !== null">Day {{ at + 1 }} · this month {{ money(current[at]) }} · last month {{ money(previous[at]) }}</template>
      <template v-else>Point at the chart to read a day.</template>
    </p>
    <details>
      <summary class="muted">Show as table</summary>
      <table>
        <thead><tr><th scope="col">Day</th><th scope="col">This month</th><th scope="col">Last month</th></tr></thead>
        <tbody>
          <tr v-for="i in days" :key="i"><th scope="row">{{ i }}</th><td>{{ money(current[i - 1]) }}</td><td>{{ money(previous[i - 1]) }}</td></tr>
        </tbody>
      </table>
    </details>
  </div>
</template>

<style scoped>
.daily {
  --mark: #257de0;
  min-width: 0;
}

:global(.app-dark .daily) {
  --mark: #338ced;
}

svg {
  display: block;
  max-width: 100%;
  touch-action: pan-y;
}

text {
  fill: var(--p-text-muted-color);
  font-size: 0.6875rem;
}

.grid {
  stroke: var(--p-content-border-color);
}

.cross {
  stroke: var(--p-text-muted-color);
}

.series {
  fill: none;
  stroke-width: 2;
  stroke-linejoin: round;
  stroke-linecap: round;
}

.series.now {
  stroke: var(--mark);
}

.series.before {
  stroke: var(--p-text-muted-color);
  stroke-dasharray: 4 4;
}

.dot {
  fill: var(--mark);
  stroke: var(--p-content-background);
  stroke-width: 2;
}

.legend {
  display: flex;
  gap: 1rem;
  justify-content: flex-end;
}

.key {
  display: inline-block;
  width: 1rem;
  vertical-align: middle;
  border-top: 2px solid var(--mark);
}

.key.before {
  border-top: 2px dashed var(--p-text-muted-color);
}

.readout {
  min-height: 1.25rem;
  margin: 0.25rem 0;
}

table {
  width: 100%;
  border-collapse: collapse;
  font-size: 0.875rem;
}

th,
td {
  padding: 0.25rem 0;
  text-align: left;
  font-weight: 400;
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}
</style>
