<script setup lang="ts">
import { ref } from 'vue'
import Button from 'primevue/button'
import Message from 'primevue/message'
import { formatMoney } from '@web/utils/money'
import { logout } from '@/api/client'
import { useMoney } from '@/stores/money'
import { useSession } from '@/stores/session'

defineEmits<{ add: [] }>()
const money = useMoney()
const session = useSession()
const leaving = ref(false)

async function signOut() {
  leaving.value = true
  try {
    await logout()
  } finally {
    leaving.value = false
  }
}
</script>

<template>
  <header class="row">
    <div>
      <h2>{{ session.user?.householdName }}</h2>
      <span class="muted">{{ session.user?.displayName }}</span>
    </div>
    <div>
      <Button icon="pi pi-refresh" text rounded aria-label="Refresh" :loading="money.loading" @click="money.load()" />
      <Button icon="pi pi-sign-out" text rounded aria-label="Sign out" :loading="leaving" :disabled="leaving" @click="signOut()" />
    </div>
  </header>

  <Message v-if="money.error" severity="error">{{ money.error }}</Message>

  <section v-if="money.netWorth">
    <span class="muted">Net worth</span>
    <div class="total">{{ formatMoney(money.netWorth.total, money.netWorth.currency) }}</div>
    <div v-for="other in money.netWorth.otherCurrencies" :key="other.currency" class="muted">
      {{ formatMoney(other.total, other.currency) }}
    </div>
  </section>

  <ul class="accounts">
    <li v-for="a in money.accounts" :key="a.id" class="row">
      <div>
        {{ a.name }}
        <div class="muted small">{{ a.visibility === 'Shared' ? 'Shared' : a.isMine ? 'Private' : a.ownerName }}</div>
      </div>
      <strong>{{ formatMoney(a.balance, a.currency) }}</strong>
    </li>
  </ul>
  <p v-if="!money.loading && !money.error && !money.accounts.length" class="muted">No accounts yet. Add one on the web app.</p>

  <Button class="add" icon="pi pi-plus" rounded size="large" aria-label="Add entry" :disabled="!money.accounts.length" @click="$emit('add')" />
</template>

<style scoped>
h2 {
  margin-bottom: 0;
}

.total {
  font-size: 2rem;
  font-weight: 700;
}

.accounts {
  list-style: none;
  padding: 0 0 6rem;
}

.accounts li {
  padding: 0.75rem 0;
  border-bottom: 1px solid var(--p-content-border-color);
}

.small {
  font-size: 0.8rem;
}

.add {
  position: fixed;
  right: 1.25rem;
  bottom: calc(1.25rem + env(safe-area-inset-bottom));
  width: 4rem;
  height: 4rem;
}
</style>
