<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Button from 'primevue/button'
import Message from 'primevue/message'
import Skeleton from 'primevue/skeleton'
import AccountDialog from '@/components/AccountDialog.vue'
import BudgetBar from '@/components/BudgetBar.vue'
import DualDate from '@/components/DualDate.vue'
import EntryList from '@/components/EntryList.vue'
import MoneyText from '@/components/MoneyText.vue'
import { accountsApi, budgetsApi, entriesApi, reportsApi } from '@/api/money'
import DailySpend from '@/components/DailySpend.vue'
import SpendDoughnut from '@/components/SpendDoughnut.vue'
import type { Budget, EntryList as EntryPage, NetWorth, Report } from '@/api/types'
import { useToday } from '@/composables/useToday'
import { useAuthStore } from '@/stores/auth'
import { useMoneyStore } from '@/stores/money'
import { usePreferencesStore } from '@/stores/preferences'
import { dailyExpense } from '@/utils/charts'
import { periodRange, toYmd } from '@/utils/dates'
import { parseError } from '@/utils/problem'
import { addMoney, previousRange, rollUp } from '@/utils/reports'

const auth = useAuthStore()
const money = useMoneyStore()
const prefs = usePreferencesStore()
const today = useToday()

const greeting = computed(() => {
  const h = today.value.getHours()
  return h < 12 ? 'Good morning' : h < 17 ? 'Good afternoon' : 'Good evening'
})

const worth = ref<NetWorth | null>(null)
const worthBefore = ref<NetWorth | null>(null) // as it stood when last month ended
const worthChange = computed(() =>
  addMoney([worth.value?.total ?? 0, -(worthBefore.value?.total ?? 0), -(worthBefore.value?.openedSince ?? 0)]),
)
const month = ref<EntryPage | null>(null)
const recent = ref<EntryPage | null>(null)
const spending = ref<Report | null>(null)
const lastMonth = ref<Report | null>(null)
const budget = ref<Budget | null>(null)
const overLines = computed(() => budget.value?.lines.filter((l) => l.left < 0).length ?? 0)
const hasBudget = computed(() => !!budget.value && (budget.value.cap !== null || budget.value.lines.length > 0))
const slices = computed(() => rollUp(spending.value?.expenseByCategory ?? [], money.categories))

/** This month up to today (the days ahead aren't zero spending, they haven't happened) and all of last month. */
const daily = computed(() => {
  const now = periodRange('thisMonth', today.value)
  const before = previousRange('thisMonth', today.value)!
  return {
    current: dailyExpense(spending.value?.days ?? [], now.from!, toYmd(today.value)),
    previous: dailyExpense(lastMonth.value?.days ?? [], before.from, before.to),
  }
})
const accounts = computed(() => money.accounts.filter((a) => prefs.settings.defaultReportScope !== 'Me' || a.isMine))
const saved = computed(() => addMoney([month.value?.sumIncome ?? 0, -(month.value?.sumExpense ?? 0)]))
const error = ref('')
const addingAccount = ref(false)

let latest = 0
async function load() {
  const mine = ++latest
  error.value = ''
  try {
    const range = periodRange('thisMonth', today.value)
    const scope = prefs.settings.defaultReportScope
    const before = previousRange('thisMonth', today.value)!
    const [w, wb, m, r, s, p, b] = await Promise.all([
      accountsApi.netWorth(scope),
      accountsApi.netWorth(scope, before.to),
      // Only its totals are shown, for the same accounts as the net worth beside them.
      entriesApi.list({ ...range, scope: prefs.settings.defaultReportScope, netWorthOnly: true, pageSize: 1 }),
      entriesApi.list({ pageSize: 10 }),
      reportsApi.get({ from: range.from!, to: range.to!, scope, netWorthOnly: true }),
      reportsApi.get({ ...before, scope, netWorthOnly: true }),
      // An extra card: if only this fails, the rest of the page still shows.
      budgetsApi.get(toYmd(today.value), scope === 'Me' ? 'Personal' : 'Household').catch(() => null),
    ])
    if (mine !== latest) return
    worth.value = w
    worthBefore.value = wb
    month.value = m
    recent.value = r
    spending.value = s
    lastMonth.value = p
    budget.value = b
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
          <span v-if="worthBefore && worthChange" class="muted">
            <MoneyText :amount="worthChange" :currency="worth.currency" :tone="worthChange > 0 ? 'in' : 'out'" sign /> since last month
          </span>
        </RouterLink>
        <RouterLink :to="{ name: 'transactions' }" class="card">
          <span class="muted">In this month</span>
          <MoneyText class="big" :amount="month.sumIncome" :currency="month.currency" tone="in" />
        </RouterLink>
        <RouterLink :to="{ name: 'transactions' }" class="card">
          <span class="muted">Out this month</span>
          <MoneyText class="big" :amount="month.sumExpense" :currency="month.currency" tone="out" />
        </RouterLink>
        <RouterLink :to="{ name: 'reports' }" class="card">
          <span class="muted">Saved{{ month.sumIncome > 0 ? ` · ${Math.round((saved / month.sumIncome) * 100)}% of income` : '' }}</span>
          <MoneyText class="big" :amount="saved" :currency="month.currency" tone="balance" />
        </RouterLink>
      </div>

      <RouterLink v-if="budget && hasBudget" :to="{ name: 'budgets' }" class="card budget">
        <span class="muted">Left to spend in this budget month</span>
        <BudgetBar :spent="budget.spent" :limit="budget.limit" :left="budget.left" :currency="budget.currency" />
        <span v-if="overLines" class="muted">{{ overLines }} {{ overLines === 1 ? 'category is' : 'categories are' }} over its limit.</span>
      </RouterLink>

      <div class="charts">
        <div v-if="spending && slices.length" class="card">
          <div class="head">
            <h2>Where it went this month</h2>
            <RouterLink :to="{ name: 'reports' }">All reports</RouterLink>
          </div>
          <SpendDoughnut :slices="slices" :total="spending.expense" :currency="spending.currency" />
        </div>
        <div v-if="spending && (spending.expense > 0 || (lastMonth?.expense ?? 0) > 0)" class="card">
          <div class="head"><h2>Daily spending</h2></div>
          <DailySpend :current="daily.current" :previous="daily.previous" :currency="spending.currency" />
        </div>
      </div>

      <template v-if="accounts.length">
        <div class="head">
          <h2>Accounts</h2>
          <RouterLink :to="{ name: 'accounts' }">Manage</RouterLink>
        </div>
        <ul class="accounts">
          <li v-for="a in accounts" :key="a.id">
            <RouterLink :to="{ name: 'account', params: { id: a.id } }">{{ a.name }}</RouterLink>
            <MoneyText :amount="a.balance" :currency="a.currency" tone="balance" />
          </li>
        </ul>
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

.budget {
  margin-top: 1rem;
}

.charts {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 22rem), 1fr));
  gap: 0.75rem;
  margin-top: 1rem;
  align-items: start;
}

.charts > .card {
  min-width: 0;
}

.charts .head {
  margin: 0 0 0.75rem;
}

.accounts {
  list-style: none;
  margin: 0.5rem 0 0;
  padding: 0;
}

.accounts li {
  display: flex;
  justify-content: space-between;
  gap: 1rem;
  padding: 0.375rem 0;
  border-bottom: 1px solid var(--p-content-border-color);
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
