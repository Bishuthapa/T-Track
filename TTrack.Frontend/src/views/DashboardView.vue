<script setup lang="ts">
import { computed } from 'vue'
import Card from 'primevue/card'
import Button from 'primevue/button'
import DualDate from '@/components/DualDate.vue'
import { useAuthStore } from '@/stores/auth'

const auth = useAuthStore()
const today = new Date()

const greeting = computed(() => {
  const h = today.getHours()
  return h < 12 ? 'Good morning' : h < 17 ? 'Good afternoon' : 'Good evening'
})
</script>

<template>
  <section>
    <h1 class="page-title">{{ greeting }}, {{ auth.user?.displayName }}</h1>
    <p class="page-subtitle"><DualDate :date="today" display="Both" inline /></p>

    <div class="grid">
      <Card class="empty">
        <template #content>
          <i class="pi pi-wallet big-icon" />
          <h2>Your money will show up here</h2>
          <p>
            T-Track is in its first stage: sign-in and your household are ready. Accounts and transactions arrive
            in the next phase — then this page shows your balances, this month's spending and what's left.
          </p>
        </template>
      </Card>

      <Card>
        <template #title>Household</template>
        <template #content>
          <p class="muted">{{ auth.user?.householdName }}</p>
          <p>You are the <strong>{{ auth.user?.role === 'Owner' ? 'owner' : 'member' }}</strong>.</p>
          <RouterLink :to="{ name: 'settings', params: { tab: 'household' } }">
            <Button :label="auth.isOwner ? 'Invite family' : 'See members'" icon="pi pi-users" outlined size="small" />
          </RouterLink>
        </template>
      </Card>
    </div>
  </section>
</template>

<style scoped>
.grid {
  display: grid;
  grid-template-columns: 2fr 1fr;
  gap: 1rem;
}

.empty :deep(.p-card-content) {
  text-align: center;
  padding: 1.5rem 1rem;
}

.empty h2 {
  margin: 0.75rem 0 0.5rem;
  font-size: 1.125rem;
}

.empty p {
  margin: 0 auto;
  max-width: 32rem;
  color: var(--p-text-muted-color);
}

.big-icon {
  font-size: 2.5rem;
  color: var(--p-primary-color);
}

.muted {
  margin-top: 0;
  color: var(--p-text-muted-color);
}

@media (max-width: 767px) {
  .grid {
    grid-template-columns: 1fr;
  }
}
</style>
