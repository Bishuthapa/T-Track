<script setup lang="ts">
defineProps<{ title: string; subtitle?: string }>()
</script>

<template>
  <div class="auth-page">
    <div class="auth-card">
      <div class="brand"><span class="logo">T</span> T-Track</div>
      <h1>{{ title }}</h1>
      <p v-if="subtitle" class="subtitle">{{ subtitle }}</p>
      <slot />
    </div>
  </div>
</template>

<style scoped>
.auth-page {
  min-height: 100vh;
  display: grid;
  place-items: center;
  padding: var(--tt-gutter);
}

.auth-card {
  width: 100%;
  max-width: 26rem;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--tt-radius);
  padding: 2rem 1.5rem;
}

.brand {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  font-weight: 700;
  margin-bottom: 1.5rem;
}

.logo {
  display: grid;
  place-items: center;
  width: 2rem;
  height: 2rem;
  border-radius: 8px;
  background: var(--p-primary-color);
  color: var(--p-primary-contrast-color);
}

h1 {
  margin: 0 0 0.25rem;
  font-size: 1.375rem;
}

.subtitle {
  margin: 0 0 1.5rem;
  color: var(--p-text-muted-color);
}
</style>
