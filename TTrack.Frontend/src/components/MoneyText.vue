<script setup lang="ts">
import { computed } from 'vue'
import { formatMoney } from '@/utils/money'

/** Money in tabular figures. tone: green in, red out, plain otherwise (UI-UX-GUIDE principle 2). */
const props = defineProps<{ amount: number; currency: string; tone?: 'in' | 'out' | 'balance'; sign?: boolean }>()
const text = computed(() => (props.sign && props.amount > 0 ? '+' : '') + formatMoney(props.amount, props.currency))
const cls = computed(() => (props.tone === 'balance' ? (props.amount < 0 ? 'out' : '') : (props.tone ?? '')))
</script>

<template>
  <span class="money tabular" :class="cls">{{ text }}</span>
</template>

<style scoped>
.money {
  white-space: nowrap;
}

.in {
  color: var(--p-green-600);
}

.out {
  color: var(--p-red-600);
}

:global(.app-dark .money.in) {
  color: var(--p-green-400);
}

:global(.app-dark .money.out) {
  color: var(--p-red-400);
}
</style>
