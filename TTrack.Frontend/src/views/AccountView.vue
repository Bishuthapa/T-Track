<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import DatePicker from 'primevue/datepicker'
import Message from 'primevue/message'
import Paginator from 'primevue/paginator'
import Skeleton from 'primevue/skeleton'
import Tag from 'primevue/tag'
import AccountDialog from '@/components/AccountDialog.vue'
import EntryList from '@/components/EntryList.vue'
import MoneyText from '@/components/MoneyText.vue'
import { accountsApi } from '@/api/money'
import type { Account, AccountDetail, LedgerPage } from '@/api/types'
import { useToday } from '@/composables/useToday'
import { useMoneyStore } from '@/stores/money'
import { accountType } from '@/utils/accountTypes'
import { fromYmd, toYmd } from '@/utils/dates'
import { lastPageStart } from '@/utils/paging'
import { parseError } from '@/utils/problem'

const PAGE = 50
const route = useRoute()
const router = useRouter()
const money = useMoneyStore()
const toast = useToast()
const confirm = useConfirm()

const id = computed(() => Number(route.params.id))
const detail = ref<AccountDetail | null>(null)
const ledger = ref<LedgerPage | null>(null)
const first = ref(0)
const error = ref('')
const editing = ref(false)
const busy = ref(false)
const account = computed(() => detail.value?.account)

// Statement: entries between two dates, with what the account held before and after.
const dates = ref<(Date | null)[] | null>(null)
const range = computed(() => {
  const [from, to] = dates.value ?? []
  return from && to ? { from: toYmd(from), to: toYmd(to) } : undefined
})
const statement = ref<{ opening: number; closing: number } | null>(null)

async function statementFor(account: Account, span: { from: string; to: string }) {
  const before = fromYmd(span.from)
  before.setDate(before.getDate() - 1)
  // A range that reaches back to the account's start opens with its opening balance: no entry in the list carries it.
  const starts = span.from <= account.openingDate && account.openingDate <= span.to
  const [opening, closing] = await Promise.all([
    starts ? account.openingBalance : accountsApi.balance(account.id, toYmd(before)),
    accountsApi.balance(account.id, span.to),
  ])
  return { opening, closing }
}

let latest = 0
async function load() {
  if (!Number.isInteger(id.value)) return // leaving the page
  const mine = ++latest
  error.value = ''
  try {
    const span = range.value
    const found = accountsApi.get(id.value)
    const [d, l, s] = await Promise.all([
      found,
      accountsApi.ledger(id.value, first.value / PAGE + 1, PAGE, span),
      span ? found.then((d) => statementFor(d.account, span)) : null,
    ])
    if (mine !== latest) return
    const back = lastPageStart(l.items.length, l.total, PAGE)
    if (back !== null) {
      first.value = back // reloads through the watcher below
      return
    }
    detail.value = d
    ledger.value = l
    statement.value = s
  } catch (e) {
    if (mine === latest) error.value = parseError(e).message
  }
}
watch(id, () => {
  first.value = 0
  detail.value = null
  dates.value = null
})
watch(range, () => (first.value = 0))
watch([id, first, range, () => money.revision, useToday()], load, { immediate: true })

/** Runs an account action with its spinner; returns the error to react to, or null when it worked. */
async function run(action: () => Promise<unknown>) {
  busy.value = true
  try {
    await action()
    return null
  } catch (e) {
    return parseError(e)
  } finally {
    busy.value = false
  }
}
const fail = (detailText: string) => toast.add({ severity: 'error', summary: 'Not changed', detail: detailText, life: 6000 })

// The question stays open when the person moves to another account (e.g. browser back), so it must keep acting on the
// account it was asked about, not on the one in the address bar.
async function archive(adjustToZero = false, target = id.value) {
  const problem = await run(() => money.archiveAccount(target, adjustToZero))
  if (!problem) return
  if (!problem.fields.balance) return fail(problem.message)
  const name = money.accounts.find((a) => a.id === target)?.name ?? 'this account'
  confirm.require({
    header: `There is still money in ${name}`, message: problem.fields.balance,
    acceptLabel: 'Correct to zero and archive', rejectLabel: 'Keep it open', accept: () => archive(true, target),
  })
}

async function unarchive() {
  const problem = await run(() => money.unarchiveAccount(id.value))
  if (problem) fail(problem.fields.name ?? problem.message)
}

function remove() {
  const target = id.value
  confirm.require({
    header: `Delete ${account.value?.name}?`, message: 'It has no entries, so nothing else is lost.', acceptLabel: 'Delete', rejectLabel: 'Keep',
    acceptProps: { severity: 'danger' },
    accept: async () => {
      const problem = await run(() => accountsApi.remove(target))
      if (problem) return fail(problem.message)
      if (id.value === target) await router.replace({ name: 'accounts' })
      await money.changed()
    },
  })
}
</script>

<template>
  <section>
    <RouterLink :to="{ name: 'accounts' }" class="back"><i class="pi pi-arrow-left" /> Accounts</RouterLink>
    <Message v-if="error" severity="error">{{ error }} <Button label="Retry" text size="small" @click="load" /></Message>
    <Skeleton v-else-if="!detail || !account || !ledger" height="10rem" />

    <template v-else>
      <div class="card">
        <div class="top">
          <div>
            <h1 class="page-title">{{ account.name }}</h1>
            <div class="muted">
              {{ accountType(account.type).label }}<template v-if="account.institution"> · {{ account.institution }}</template> ·
              <i :class="account.visibility === 'Private' ? 'pi pi-lock' : 'pi pi-users'" />
              {{ account.visibility === 'Private' ? 'Only you' : account.isMine ? 'Shared' : `Shared by ${account.ownerName}` }}
              <Tag v-if="account.isArchived" value="Archived" severity="secondary" />
            </div>
          </div>
          <div class="buttons">
            <Button v-if="!account.isArchived" label="Add entry" icon="pi pi-plus" @click="money.openNew(account.id)" />
            <template v-if="account.canManage">
              <Button v-if="!account.isArchived" label="Edit" severity="secondary" outlined @click="editing = true" />
              <Button v-if="account.isArchived" label="Unarchive" severity="secondary" outlined :loading="busy" @click="unarchive" />
              <Button v-else-if="detail.canDelete" label="Delete" severity="danger" text :loading="busy" @click="remove" />
              <Button v-else label="Archive" severity="secondary" text :loading="busy" @click="archive()" />
            </template>
          </div>
        </div>
        <div class="figures">
          <div>
            <div class="muted">{{ account.balance < 0 && accountType(account.type).owed ? 'You owe' : 'Balance' }}</div>
            <MoneyText class="big" :amount="account.balance" :currency="account.currency" tone="balance" />
          </div>
          <div>
            <div class="muted">In this month</div>
            <MoneyText :amount="detail.monthIn" :currency="account.currency" tone="in" />
          </div>
          <div>
            <div class="muted">Out this month</div>
            <MoneyText :amount="detail.monthOut" :currency="account.currency" tone="out" />
          </div>
        </div>
      </div>

      <div class="statement">
        <DatePicker v-model="dates" selection-mode="range" date-format="d M yy" placeholder="Statement: from – to" show-icon show-button-bar aria-label="Statement dates" />
        <template v-if="statement">
          <span class="muted">Opening</span> <MoneyText :amount="statement.opening" :currency="account.currency" tone="balance" />
          <span class="muted">Closing</span> <MoneyText :amount="statement.closing" :currency="account.currency" tone="balance" />
          <Button label="Clear" text size="small" @click="dates = null" />
        </template>
      </div>

      <EntryList v-if="ledger.items.length" :rows="ledger.items" :currency="account.currency" />
      <p v-else class="muted empty">{{ range ? 'No entries in these dates.' : 'No entries yet.' }}</p>
      <Paginator v-if="ledger.total > PAGE" v-model:first="first" :rows="PAGE" :total-records="ledger.total" />

      <AccountDialog v-model:open="editing" :account="account" :home-currency="account.currency" />
    </template>
  </section>
</template>

<style scoped>
.back {
  display: inline-flex;
  align-items: center;
  gap: 0.375rem;
  margin-bottom: 0.75rem;
  text-decoration: none;
}

.card {
  padding: 1.25rem;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--tt-radius);
}

.top,
.figures {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  gap: 1rem;
}

.figures {
  justify-content: flex-start;
  align-items: flex-end;
  gap: 1rem 2.5rem;
  margin-top: 1.25rem;
}

.buttons {
  display: flex;
  flex-wrap: wrap;
  gap: 0.5rem;
  align-items: flex-start;
}

.big {
  font-size: 2rem;
  font-weight: 700;
  line-height: 1.2;
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}

.statement {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem 0.75rem;
  margin: 1rem 0 0.5rem;
}

.empty {
  text-align: center;
  padding: 2rem 1rem;
}
</style>
