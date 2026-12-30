<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import Button from 'primevue/button'
import DatePicker from 'primevue/datepicker'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Paginator from 'primevue/paginator'
import Select from 'primevue/select'
import Skeleton from 'primevue/skeleton'
import EntryList from '@/components/EntryList.vue'
import MoneyText from '@/components/MoneyText.vue'
import { entriesApi, tagsApi } from '@/api/money'
import type { EntryList as EntryPage, TransactionType } from '@/api/types'
import { useToday } from '@/composables/useToday'
import { useMoneyStore } from '@/stores/money'
import { PERIODS, periodRange, toYmd, type Period } from '@/utils/dates'
import { lastPageStart } from '@/utils/paging'
import { parseError } from '@/utils/problem'

const PAGE = 50
const money = useMoneyStore()

const filter = reactive({
  period: 'thisMonth' as Period,
  custom: null as (Date | null)[] | null,
  accountId: null as number | null,
  type: null as TransactionType | null,
  categoryId: null as number | null,
  tag: null as string | null,
  q: '',
})
const first = ref(0)
const tags = ref<string[]>([])
const page = ref<EntryPage | null>(null)
const loading = ref(false)
const error = ref('')

const TYPES: { label: string; value: TransactionType }[] = [
  { label: 'Expense', value: 'Expense' },
  { label: 'Income', value: 'Income' },
  { label: 'Transfer', value: 'Transfer' },
  { label: 'Correction', value: 'Adjustment' },
]
const categories = computed(() => [...money.categoryOptions('Expense', 'all'), ...money.categoryOptions('Income', 'all')])
const rows = computed(() => (page.value?.items ?? []).map((entry) => ({ entry })))
const filtered = computed(() => filter.accountId || filter.type || filter.categoryId || filter.tag || filter.q || filter.period !== 'all')

function range() {
  if (filter.period !== 'custom') return periodRange(filter.period, new Date())
  const [from, to] = filter.custom ?? []
  return from ? { from: toYmd(from), to: toYmd(to ?? from) } : {}
}

let latest = 0
async function load() {
  const mine = ++latest
  loading.value = true
  error.value = ''
  try {
    const result = await entriesApi.list({
      ...range(), accountId: filter.accountId, type: filter.type, categoryId: filter.categoryId, tag: filter.tag, q: filter.q.trim(),
      page: first.value / PAGE + 1, pageSize: PAGE,
    })
    if (mine !== latest) return
    const back = lastPageStart(result.items.length, result.total, PAGE)
    if (back !== null) first.value = back // reloads through the watcher below
    else page.value = result
  } catch (e) {
    if (mine === latest) error.value = parseError(e).message
  } finally {
    if (mine === latest) loading.value = false
  }
}

// A changed filter starts again at page one; typing waits for a short pause.
let timer: ReturnType<typeof setTimeout> | undefined
watch(filter, () => {
  clearTimeout(timer)
  timer = setTimeout(() => {
    if (first.value === 0) void load()
    else first.value = 0
  }, 250)
})
watch([first, () => money.revision, useToday()], load, { immediate: true })
watch(
  () => money.revision,
  () => void tagsApi.list().then((list) => (tags.value = list), () => (tags.value = [])),
  { immediate: true },
)
</script>

<template>
  <section>
    <div class="head">
      <h1 class="page-title">Transactions</h1>
      <Button label="Add entry" icon="pi pi-plus" title="Shortcut: N" @click="money.openNew(filter.accountId)" />
    </div>

    <div class="filters">
      <Select v-model="filter.period" :options="PERIODS" option-label="label" option-value="value" aria-label="Period" />
      <DatePicker v-if="filter.period === 'custom'" v-model="filter.custom" selection-mode="range" date-format="d M yy" placeholder="From – to" show-icon aria-label="Dates" />
      <Select v-model="filter.accountId" :options="money.accounts" option-label="name" option-value="id" placeholder="Any account" show-clear aria-label="Account" />
      <Select v-model="filter.type" :options="TYPES" option-label="label" option-value="value" placeholder="Any kind" show-clear aria-label="Kind" />
      <Select v-model="filter.categoryId" :options="categories" option-label="name" option-value="id" placeholder="Any category" show-clear aria-label="Category" />
      <Select v-if="tags.length || filter.tag" v-model="filter.tag" :options="tags" placeholder="Any tag" show-clear aria-label="Tag" />
      <InputText v-model="filter.q" type="search" placeholder="Search note, payee, category, tag" aria-label="Search" />
    </div>

    <Message v-if="error" severity="error">{{ error }} <Button label="Retry" text size="small" @click="load" /></Message>
    <Skeleton v-else-if="!page" height="12rem" />
    <div v-else :class="{ stale: loading }">
      <div class="totals">
        <span>{{ page.total }} {{ page.total === 1 ? 'entry' : 'entries' }}</span>
        <span>In <MoneyText :amount="page.sumIncome" :currency="page.currency" tone="in" /></span>
        <span>Out <MoneyText :amount="page.sumExpense" :currency="page.currency" tone="out" /></span>
      </div>
      <EntryList v-if="rows.length" :rows="rows" />
      <p v-else class="empty">{{ filtered ? 'Nothing matches these filters.' : 'No entries yet. Press N to add the first one.' }}</p>
      <Paginator v-if="page.total > PAGE" v-model:first="first" :rows="PAGE" :total-records="page.total" />
    </div>
  </section>
</template>

<style scoped>
.head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 1rem;
  margin-bottom: 1rem;
}

.filters {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(10.5rem, 1fr));
  gap: 0.5rem;
  margin-bottom: 1rem;
}

.totals {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem 1.5rem;
  font-weight: 600;
}

.totals > span:first-child {
  font-weight: 400;
  color: var(--p-text-muted-color);
}

.stale {
  opacity: 0.6;
}

.empty {
  text-align: center;
  color: var(--p-text-muted-color);
  padding: 2rem 1rem;
}
</style>
