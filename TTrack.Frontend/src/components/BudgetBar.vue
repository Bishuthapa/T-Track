<script setup lang="ts">
import { computed } from 'vue'
import MoneyText from './MoneyText.vue'
import { budgetState } from '@/utils/budgets'

/** Spent of a limit, and what is left or over in words: the colour only repeats it. */
const props = defineProps<{ spent: number; limit: number; left: number; currency: string }>()
const state = computed(() => budgetState(props.spent, props.limit))
</script>

<template>
  <div>
    <div class="numbers">
      <span class="muted"><MoneyText :amount="spent" :currency="currency" /> of <MoneyText :amount="limit" :currency="currency" /></span>
      <span :class="state.tone">
        <MoneyText :amount="Math.abs(left)" :currency="currency" /> {{ left < 0 ? 'over' : 'left' }}
      </span>
    </div>
    <div class="track" aria-hidden="true"><div class="fill" :class="state.tone" :style="{ width: `${state.percent}%` }" /></div>
  </div>
</template>

<style scoped>
.numbers {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  gap: 0.5rem;
  font-size: 0.875rem;
}

.track {
  height: 0.5rem;
  margin-top: 0.25rem;
  border-radius: 1rem;
  background: var(--p-content-border-color);
}

.fill {
  height: 100%;
  border-radius: 1rem;
  background: var(--p-primary-color);
}

.fill.near {
  background: var(--p-amber-500);
}

.fill.over {
  background: var(--p-red-500);
}

span.over {
  color: var(--p-red-500);
  font-weight: 600;
}

span.over :deep(.money) {
  color: inherit;
}

.muted {
  color: var(--p-text-muted-color);
}
</style>
