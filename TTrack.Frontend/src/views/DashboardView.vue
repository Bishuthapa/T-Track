<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Button from 'primevue/button'
import Message from 'primevue/message'
import Skeleton from 'primevue/skeleton'
import AccountDialog from '@/components/AccountDialog.vue'
import DualDate from '@/components/DualDate.vue'
import EntryList from '@/components/EntryList.vue'
import MoneyText from '@/components/MoneyText.vue'
import { accountsApi, entriesApi, reportsApi } from '@/api/money'
import CategoryBars from '@/components/CategoryBars.vue'
import type { EntryList as EntryPage, NetWorth, Report } from '@/api/types'
import { useToday } from '@/composables/useToday'
import { useAuthStore } from '@/stores/auth'
import { useMoneyStore } from '@/stores/money'
import { usePreferencesStore } from '@/stores/preferences'
import { periodRange } from '@/utils/dates'
import { parseError } from '@/utils/problem'
import { rollUp } from '@/utils/reports'

const auth = useAuthStore()
const money = useMoneyStore()
const prefs = usePreferencesStore()
const today = useToday()

const greeting = computed(() => {
  const h = today.value.getHours()
  return h < 12 ? 'Good morning' : h < 17 ? 'Good afternoon' : 'Good evening'
})

const worth = ref<NetWorth | null>(null)
const month = ref<EntryPage | null>(null)
const recent = ref<EntryPage | null>(null)
const spending = ref<Report | null>(null)
/** The five largest; the Reports page has the rest. */
const top = computed(() => rollUp(spending.value?.expenseByCategory ?? [], money.categories).slice(0, 5))
const error = ref('')
const addingAccount = ref(false)

let latest = 0
async function load() {
  const mine = ++latest
  error.value = ''
  try {
    const range = periodRange('thisMonth', today.value)
    const [w, m, r, s] = await Promise.all([
      accountsApi.netWorth(prefs.settings.defaultReportScope),
      // Only its totals are shown, for the same accounts as the net worth beside them.
      entriesApi.list({ ...range, scope: prefs.settings.defaultReportScope, netWorthOnly: true, pageSize: 1 }),
      entriesApi.list({ pageSize: 8 }),
      reportsApi.get({ from: range.from!, to: range.to!, scope: prefs.settings.defaultReportScope, netWorthOnly: true }),
    ])
    if (mine !== latest) return
    worth.value = w
    month.value = m
    recent.value = r
    spending.value = s
  } catch (e) {
    if (mine === latest) error.value = parseError(e).message
  }
}
watch([() => money.revision, today], load, { immediate: true })

/** This page needs both its own figures and the shared account list. */
const problem = computed(() => error.value || (money.loaded ? '' : money.loadError))
function retry() {
  if (!money.loaded) void money.load()
  void load()
}
</script>

<template>
  <section>
    <h1 class="page-title">{{ greeting }}, {{ auth.user?.displayName }}</h1>
    <p class="page-subtitle"><DualDate :date="today" display="Both" inline /></p>

    <Message v-if="problem" severity="error">{{ problem }} <Button label="Retry" text size="small" @click="retry" /></Message>
    <Skeleton v-else-if="!worth || !month || !recent || !money.loaded" height="8rem" />

    <div v-else-if="!money.accounts.length && !recent.total" class="card start">
      <i class="pi pi-wallet" />
      <h2>Where is your money right now?</h2>
      <p>Add your first account — pocket cash, a bank account, eSewa — with what's in it today. After that you record what comes in and goes out.</p>
      <Button label="Add your first account" icon="pi pi-plus" @click="addingAccount = true" />
    </div>

    <template v-else>
      <p v-if="!money.accounts.length" class="muted">
        All your accounts are archived. <RouterLink :to="{ name: 'accounts' }">Add or unarchive one</RouterLink> to record new entries.
      </p>
      <div class="figures">
        <RouterLink :to="{ name: 'accounts' }" class="card">
          <span class="muted">{{ prefs.settings.defaultReportScope === 'Me' ? 'My net worth' : 'Net worth' }}</span>
          <MoneyText class="big" :amount="worth.total" :currency="worth.currency" tone="balance" />
        </RouterLink>
        <RouterLink :to="{ name: 'transactions' }" class="card">
          <span class="muted">In this month</span>
          <MoneyText class="big" :amount="month.sumIncome" :currency="month.currency" tone="in" />
        </RouterLink>
        <RouterLink :to="{ name: 'transactions' }" class="card">
          <span class="muted">Out this month</span>
          <MoneyText class="big" :amount="month.sumExpense" :currency="month.currency" tone="out" />
        </RouterLink>
      </div>

      <template v-if="spending && top.length">
        <div class="head">
          <h2>Where it went this month</h2>
          <RouterLink :to="{ name: 'reports' }">All reports</RouterLink>
        </div>
        <CategoryBars :slices="top" :total="spending.expense" :currency="spending.currency" />
      </template>

      <div class="head">
        <h2>Latest entries</h2>
        <Button label="Add entry" icon="pi pi-plus" size="small" title="Shortcut: N" @click="money.openNew()" />
      </div>
      <EntryList v-if="recent.items.length" :rows="recent.items.map((entry) => ({ entry }))" />
      <p v-else class="muted">Nothing recorded yet. Press <kbd>N</kbd> anywhere to add an entry.</p>
    </template>

    <AccountDialog v-model:open="addingAccount" :home-currency="worth?.currency ?? 'NPR'" />
  </section>
</template>

<style scoped>
.card {
  display: block;
  padding: 1.25rem;
  color: inherit;
  text-decoration: none;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--tt-radius);
}

.figures {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(13rem, 1fr));
  gap: 0.75rem;
}

.figures .card {
  display: flex;
  flex-direction: column;
}

.big {
  font-size: 1.5rem;
  font-weight: 700;
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}

.start {
  text-align: center;
  padding: 2.5rem 1.25rem;
}

.start > i {
  font-size: 2.5rem;
  color: var(--p-primary-color);
}

.start p {
  max-width: 30rem;
  margin: 0 auto 1.25rem;
  color: var(--p-text-muted-color);
}

.head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-top: 1.5rem;
}

h2 {
  margin: 0.75rem 0 0.5rem;
  font-size: 1.125rem;
}

.head h2 {
  margin: 0;
}
</style>
