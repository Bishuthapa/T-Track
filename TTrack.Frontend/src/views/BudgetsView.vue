<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import Message from 'primevue/message'
import SelectButton from 'primevue/selectbutton'
import Skeleton from 'primevue/skeleton'
import BudgetBar from '@/components/BudgetBar.vue'
import BudgetDialog from '@/components/BudgetDialog.vue'
import CategoryMark from '@/components/CategoryMark.vue'
import DualDate from '@/components/DualDate.vue'
import MoneyText from '@/components/MoneyText.vue'
import { budgetsApi } from '@/api/money'
import { useToday } from '@/composables/useToday'
import { useMoneyStore } from '@/stores/money'
import { usePreferencesStore } from '@/stores/preferences'
import { fromYmd, toYmd } from '@/utils/dates'
import { parseError } from '@/utils/problem'
import { addMoney } from '@/utils/reports'
import type { Budget, BudgetScope } from '@/api/types'

const money = useMoneyStore()
const prefs = usePreferencesStore()
const today = useToday()
const toast = useToast()

const SCOPES: { label: string; value: BudgetScope }[] = [
  { label: 'Household', value: 'Household' },
  { label: 'Just me', value: 'Personal' },
]
const scope = ref<BudgetScope>(prefs.settings.defaultReportScope === 'Me' ? 'Personal' : 'Household')
/** Any day of the month on screen; null follows today. The server says where that month starts and ends. */
const picked = ref<string | null>(null)
const date = computed(() => picked.value ?? toYmd(today.value))

const budget = ref<Budget | null>(null)
const loading = ref(false)
const error = ref('')
const editing = ref(false)
const copying = ref(false)

let latest = 0
async function load() {
  const mine = ++latest
  loading.value = true
  error.value = ''
  try {
    const result = await budgetsApi.get(date.value, scope.value)
    if (mine === latest) budget.value = result
  } catch (e) {
    if (mine === latest) error.value = parseError(e).message
  } finally {
    if (mine === latest) loading.value = false
  }
}
watch([date, scope, () => money.revision], load, { immediate: true })

/** This page needs both its own figures and the shared category list. */
const problem = computed(() => error.value || (money.loaded ? '' : money.loadError))
function retry() {
  if (!money.loaded) void money.load()
  void load()
}

/** To the month before (-1) or after (+1): the day just outside this one. */
function step(direction: -1 | 1) {
  if (!budget.value) return
  const day = fromYmd(direction < 0 ? budget.value.from : budget.value.to)
  day.setDate(day.getDate() + direction)
  picked.value = toYmd(day)
}

async function copy() {
  copying.value = true
  try {
    await budgetsApi.copy(budget.value!.from, scope.value)
    toast.add({ severity: 'success', summary: 'Copied from last month', life: 2000 })
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: 'Not copied', detail: parseError(e).message, life: 5000 })
  } finally {
    copying.value = false
  }
}

const category = (id: number) => money.categories.find((c) => c.id === id)
const planned = computed(() => !!budget.value && (budget.value.cap !== null || budget.value.lines.length > 0))
</script>

<template>
  <section>
    <h1 class="page-title">Budgets</h1>

    <div class="filters">
      <SelectButton v-model="scope" :options="SCOPES" option-label="label" option-value="value" :allow-empty="false" aria-label="Whose budget" />
      <div v-if="budget" class="month">
        <Button icon="pi pi-chevron-left" text rounded aria-label="Month before" @click="step(-1)" />
        <span><DualDate :date="budget.from" inline /> – <DualDate :date="budget.to" inline /></span>
        <Button icon="pi pi-chevron-right" text rounded aria-label="Month after" @click="step(1)" />
        <Button v-if="picked" label="This month" text size="small" @click="picked = null" />
      </div>
    </div>

    <Message v-if="problem" severity="error">{{ problem }} <Button label="Retry" text size="small" @click="retry" /></Message>
    <Skeleton v-else-if="!budget || !money.loaded" height="12rem" />
    <div v-else :class="{ stale: loading }">
      <p class="muted">
        {{ scope === 'Household' ? 'Spending from shared accounts.' : 'Spending from your own accounts. Only you see this budget.' }}
      </p>

      <div v-if="!planned" class="card start">
        <p>No budget for this month yet.</p>
        <template v-if="budget.canEdit">
          <Button label="Set a budget" icon="pi pi-plus" :disabled="loading" @click="editing = true" />
          <Button v-if="budget.canCopy" label="Copy last month" icon="pi pi-copy" severity="secondary" :loading="copying" :disabled="copying || loading" @click="copy" />
        </template>
        <p v-else class="muted">The household owner sets this one.</p>
      </div>

      <template v-else>
        <div class="card">
          <div class="head">
            <h2>{{ budget.cap === null ? 'All limits together' : 'Whole month' }}</h2>
            <Button v-if="budget.canEdit" label="Edit" icon="pi pi-pencil" text size="small" :disabled="loading" @click="editing = true" />
          </div>
          <BudgetBar :spent="budget.spent" :limit="budget.limit" :left="budget.left" :currency="budget.currency" />
        </div>

        <ul v-if="budget.lines.length" class="lines">
          <li v-for="l in budget.lines" :key="l.categoryId">
            <div class="name">
              <CategoryMark :color="category(l.categoryId)?.color ?? null" :icon="category(l.categoryId)?.icon ?? null" />
              {{ category(l.categoryId)?.name ?? 'Category' }}
              <span v-if="l.carried" class="muted">
                ({{ l.carried > 0 ? 'includes' : 'less' }} <MoneyText :amount="Math.abs(l.carried)" :currency="budget.currency" /> from before)
              </span>
            </div>
            <BudgetBar :spent="l.spent" :limit="addMoney([l.limit, l.carried])" :left="l.left" :currency="budget.currency" />
          </li>
        </ul>
      </template>

      <template v-if="budget.unbudgeted.length">
        <h2>Spent with no limit set</h2>
        <ul class="plain">
          <li v-for="u in budget.unbudgeted" :key="u.categoryId">
            <span>{{ category(u.categoryId)?.name ?? 'Category' }}</span><MoneyText :amount="u.total" :currency="budget.currency" />
          </li>
        </ul>
      </template>
    </div>

    <BudgetDialog v-model:open="editing" :budget="budget" :scope="scope" @saved="load" />
  </section>
</template>

<style scoped>
.filters,
.month {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
}

.card {
  padding: 1rem 1.25rem;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--tt-radius);
}

.start {
  text-align: center;
}

.start button {
  margin: 0 0.25rem;
}

.head {
  display: flex;
  justify-content: space-between;
  align-items: center;
}

h2 {
  font-size: 1.125rem;
}

.head h2 {
  margin: 0 0 0.5rem;
}

.lines,
.plain {
  list-style: none;
  margin: 0;
  padding: 0;
}

.lines li {
  padding: 0.75rem 0;
  border-bottom: 1px solid var(--p-content-border-color);
}

.name {
  margin-bottom: 0.25rem;
}

.plain li {
  display: flex;
  justify-content: space-between;
  gap: 1rem;
  padding: 0.375rem 0;
  border-bottom: 1px solid var(--p-content-border-color);
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}

.stale {
  opacity: 0.6;
}
</style>
