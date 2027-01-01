<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import Button from 'primevue/button'
import DatePicker from 'primevue/datepicker'
import Message from 'primevue/message'
import Select from 'primevue/select'
import SelectButton from 'primevue/selectbutton'
import Skeleton from 'primevue/skeleton'
import CategoryBars from '@/components/CategoryBars.vue'
import MoneyText from '@/components/MoneyText.vue'
import { householdApi } from '@/api/household'
import { reportsApi } from '@/api/money'
import type { Report, ReportScope } from '@/api/types'
import { useToday } from '@/composables/useToday'
import { useMoneyStore } from '@/stores/money'
import { usePreferencesStore } from '@/stores/preferences'
import { periodRange, PERIODS, toYmd, type Period } from '@/utils/dates'
import { parseError } from '@/utils/problem'
import { addMoney, lastMonths, monthlyFlow, previousRange, rollUp } from '@/utils/reports'

const money = useMoneyStore()
const prefs = usePreferencesStore()
const today = useToday()

/** "All time" has no dates, and a report needs both. */
const periods = computed(() => {
  const list = PERIODS.filter((p) => p.value !== 'all')
  // AD and BS months have their own choices; only a salary-day budget month needs one of its own.
  if (startDay.value) list.splice(3, 0, { label: 'This budget month', value: 'budgetMonth' })
  return list
})
const startDay = ref<number | null>(null)
onMounted(async () => {
  try {
    const s = await householdApi.settings()
    if (s.budgetMonthMode === 'FromDay') startDay.value = s.budgetMonthStartDay
  } catch {
    // The other periods still work; the report itself says when the server can't be reached.
  }
})
const SCOPES: { label: string; value: ReportScope }[] = [
  { label: 'Household', value: 'Household' },
  { label: 'Just me', value: 'Me' },
]
const period = ref<Period>(prefs.settings.calendarDisplay === 'BS' ? 'thisBsMonth' : 'thisMonth')
const custom = ref<(Date | null)[] | null>(null)
const scope = ref<ReportScope>(prefs.settings.defaultReportScope)

const report = ref<Report | null>(null)
const before = ref<Report | null>(null)
const year = ref<Report | null>(null)
const worth = ref<{ date: string; total: number }[]>([])
const loading = ref(false)
const error = ref('')

const range = computed(() => {
  if (period.value !== 'custom') return periodRange(period.value, today.value, startDay.value ?? 1)
  const [from, to] = custom.value ?? []
  return from && to ? { from: toYmd(from), to: toYmd(to) } : {}
})
const months = computed(() => lastMonths(today.value, prefs.settings.calendarDisplay === 'BS' ? 'BS' : 'AD'))

let latest = 0
async function load() {
  const { from, to } = range.value
  if (!from || !to) return // still picking dates
  const mine = ++latest
  loading.value = true
  error.value = ''
  try {
    const previous = previousRange(period.value, today.value, startDay.value ?? 1)
    // Net worth at each month end; the running month is taken as of today.
    const ends = months.value.map((m) => (m.to > toYmd(today.value) ? toYmd(today.value) : m.to))
    const [now, prior, twelve, points] = await Promise.all([
      reportsApi.get({ from, to, scope: scope.value }),
      previous ? reportsApi.get({ ...previous, scope: scope.value }) : null,
      reportsApi.get({ from: months.value[0]!.from, to: months.value.at(-1)!.to, scope: scope.value }),
      reportsApi.netWorth(ends, scope.value),
    ])
    if (mine !== latest) return
    report.value = now
    before.value = prior
    year.value = twelve
    worth.value = points
  } catch (e) {
    if (mine !== latest) return
    const { message, fields } = parseError(e)
    error.value = fields.to ?? message // no field to highlight here
  } finally {
    if (mine === latest) loading.value = false
  }
}
watch([range, scope, months, () => money.revision], load, { immediate: true })

/** This page needs both its own figures and the shared category list. */
const problem = computed(() => error.value || (money.loaded ? '' : money.loadError))
function retry() {
  if (!money.loaded) void money.load()
  void load()
}

const spent = computed(() => rollUp(report.value?.expenseByCategory ?? [], money.categories))
const earned = computed(() => rollUp(report.value?.incomeByCategory ?? [], money.categories))
const spentBefore = computed(() => before.value && new Map(rollUp(before.value.expenseByCategory, money.categories).map((s) => [s.id, s.total])))
const saved = computed(() => addMoney([report.value?.income ?? 0, -(report.value?.expense ?? 0)]))
const savingsRate = computed(() => (report.value && report.value.income > 0 ? Math.round((saved.value / report.value.income) * 100) : null))

/** "Choose dates" with a date still missing: whatever was loaded before belongs to another period. */
const unpicked = computed(() => period.value === 'custom' && !range.value.from)

const flow = computed(() => monthlyFlow(year.value?.days ?? [], months.value))
const tallest = computed(() => Math.max(1, ...flow.value.flatMap((m) => [m.income, m.expense])))
</script>

<template>
  <section>
    <h1 class="page-title">Reports</h1>

    <div class="filters">
      <Select v-model="period" :options="periods" option-label="label" option-value="value" aria-label="Period" />
      <DatePicker v-if="period === 'custom'" v-model="custom" selection-mode="range" date-format="d M yy" placeholder="From – to" show-icon aria-label="Dates" />
      <SelectButton v-model="scope" :options="SCOPES" option-label="label" option-value="value" :allow-empty="false" aria-label="Whose money" />
    </div>

    <p v-if="unpicked" class="muted">Pick both dates to see the report.</p>
    <Message v-else-if="problem" severity="error">{{ problem }} <Button label="Retry" text size="small" @click="retry" /></Message>
    <Skeleton v-else-if="!report || !year || !money.loaded" height="12rem" />
    <div v-else :class="{ stale: loading }">
      <div class="totals">
        <div><span class="muted">Money in</span><MoneyText class="big" :amount="report.income" :currency="report.currency" tone="in" /></div>
        <div><span class="muted">Money out</span><MoneyText class="big" :amount="report.expense" :currency="report.currency" tone="out" /></div>
        <div>
          <span class="muted">Saved{{ savingsRate === null ? '' : ` · ${savingsRate}% of income` }}</span>
          <MoneyText class="big" :amount="saved" :currency="report.currency" tone="balance" />
        </div>
      </div>

      <p v-if="report.adjustments" class="muted">
        Balance corrections: <MoneyText :amount="report.adjustments" :currency="report.currency" tone="balance" />. Neither money in nor out.
      </p>

      <h2>Spending by category</h2>
      <CategoryBars v-if="spent.length" :slices="spent" :total="report.expense" :currency="report.currency" :previous="spentBefore ?? undefined" detailed />
      <p v-else class="muted">Nothing spent in this period.</p>

      <h2>Income by category</h2>
      <CategoryBars v-if="earned.length" :slices="earned" :total="report.income" :currency="report.currency" detailed />
      <p v-else class="muted">No income in this period.</p>

      <template v-if="scope === 'Household' && report.sharedByMember.length">
        <h2>Shared spending by member</h2>
        <ul class="plain">
          <li v-for="m in report.sharedByMember" :key="m.name">
            <span>{{ m.name }}</span><MoneyText :amount="m.total" :currency="report.currency" />
          </li>
        </ul>
      </template>

      <template v-if="report.topPayees.length">
        <h2>Top payees</h2>
        <ul class="plain">
          <li v-for="p in report.topPayees" :key="p.name">
            <span>{{ p.name }}</span><MoneyText :amount="p.total" :currency="report.currency" />
          </li>
        </ul>
      </template>

      <template v-if="report.spendingByTag.length">
        <h2>Spending by tag</h2>
        <ul class="plain">
          <li v-for="t in report.spendingByTag" :key="t.name">
            <span>#{{ t.name }}</span><MoneyText :amount="t.total" :currency="report.currency" />
          </li>
        </ul>
      </template>

      <h2>Last 12 months</h2>
      <table class="flow">
        <thead>
          <tr><th scope="col">Month</th><th scope="col">In</th><th scope="col">Out</th><th scope="col">Net worth</th></tr>
        </thead>
        <tbody>
          <tr v-for="(m, i) in flow" :key="m.from">
            <th scope="row">{{ m.label }}</th>
            <td>
              <MoneyText :amount="m.income" :currency="year.currency" />
              <div class="bar in-bar" aria-hidden="true" :style="{ width: `${(m.income / tallest) * 100}%` }" />
            </td>
            <td>
              <MoneyText :amount="m.expense" :currency="year.currency" />
              <div class="bar out-bar" aria-hidden="true" :style="{ width: `${(m.expense / tallest) * 100}%` }" />
            </td>
            <td><MoneyText v-if="worth[i]" :amount="worth[i].total" :currency="year.currency" tone="balance" /></td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>

<style scoped>
.filters {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  margin-bottom: 1rem;
}

.totals {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(11rem, 1fr));
  gap: 0.75rem;
}

.totals > div {
  display: flex;
  flex-direction: column;
  padding: 1rem;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--tt-radius);
}

.big {
  font-size: 1.375rem;
  font-weight: 700;
}

h2 {
  margin: 1.5rem 0 0.5rem;
  font-size: 1.125rem;
}

.plain {
  list-style: none;
  margin: 0;
  padding: 0;
}

.plain li {
  display: flex;
  justify-content: space-between;
  gap: 1rem;
  padding: 0.375rem 0;
  border-bottom: 1px solid var(--p-content-border-color);
}

.flow {
  font-size: 0.875rem;
  width: 100%;
  border-collapse: collapse;
  table-layout: fixed;
}

.flow th,
.flow td {
  padding: 0.375rem 0.5rem 0.375rem 0;
  text-align: left;
  vertical-align: top;
  font-weight: 400;
  border-bottom: 1px solid var(--p-content-border-color);
}

.flow thead th {
  font-weight: 600;
}

.bar {
  height: 0.25rem;
  border-radius: 1rem;
}

.in-bar {
  background: var(--p-green-500);
}

.out-bar {
  background: var(--p-red-500);
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}

.stale {
  opacity: 0.6;
}
</style>
