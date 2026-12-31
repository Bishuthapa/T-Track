<script setup lang="ts">
/** A category's icon in its colour; a dot when it has a colour only, nothing when it has neither. */
defineProps<{ color?: string | null; icon?: string | null }>()
</script>

<template>
  <i v-if="icon" class="pi" :class="icon" :style="{ color: color ?? undefined }" aria-hidden="true" />
  <span v-else-if="color" class="dot" :style="{ background: color }" aria-hidden="true" />
</template>

<style scoped>
.dot {
  display: inline-block;
  width: 0.625rem;
  height: 0.625rem;
  border-radius: 50%;
}
</style>
