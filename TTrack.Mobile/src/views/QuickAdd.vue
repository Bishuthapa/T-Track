<script setup lang="ts">
import { computed, ref } from 'vue'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import type { SaveEntry } from '@web/api/types'
import { useRequestId } from '@web/composables/useRequestId'
import { toYmd } from '@web/utils/dates'
import { currencySymbol } from '@web/utils/money'
import { groupAmount, pressKey } from '@/amount'
import { errorText } from '@/api/errors'
import { useMoney } from '@/stores/money'
import { useSession } from '@/stores/session'

const emit = defineEmits<{ close: [] }>()
const money = useMoney()
const session = useSession()
const requestId = useRequestId()

const LAST_ACCOUNT = `ttrack.lastAccount.${session.user!.userId}`
const RECENT = `ttrack.recentCategories.${session.user!.userId}`
const recent: number[] = JSON.parse(localStorage.getItem(RECENT) ?? '[]')

const type = ref<'Expense' | 'Income'>('Expense')
const amount = ref('')
const categoryId = ref<number | null>(null)
const last = Number(localStorage.getItem(LAST_ACCOUNT))
const accountId = ref<number | null>((money.accounts.find((a) => a.id === last) ?? money.accounts[0])?.id ?? null)
const note = ref('')
const error = ref('')
const saving = ref(false)

const account = computed(() => money.accounts.find((a) => a.id === accountId.value))
const rank = (id: number) => (recent.indexOf(id) + 1 || recent.length + 1)
const categories = computed(() =>
  money.categories.filter((c) => c.kind === type.value && !c.isArchived).sort((a, b) => rank(a.id) - rank(b.id)),
)

function setType(next: 'Expense' | 'Income') {
  type.value = next
  categoryId.value = null
}

async function save() {
  if (saving.value) return
  if (!(Number(amount.value) > 0)) return void (error.value = 'Enter an amount.')
  if (!categoryId.value) return void (error.value = 'Pick a category.')
  if (!accountId.value) return void (error.value = 'Pick an account.')

  const entry: SaveEntry = {
    type: type.value, date: toYmd(new Date()), amount: Number(amount.value),
    accountId: accountId.value, categoryId: categoryId.value, note: note.value || null,
  }
  entry.clientRequestId = requestId.idFor(JSON.stringify(entry))
  error.value = ''
  saving.value = true
  try {
    await money.add(entry)
    localStorage.setItem(LAST_ACCOUNT, String(accountId.value))
    localStorage.setItem(RECENT, JSON.stringify([categoryId.value, ...recent.filter((id) => id !== categoryId.value)].slice(0, 8)))
    emit('close')
  } catch (e) {
    error.value = errorText(e) // the form stays as typed; Save again is safe (same request id)
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <div class="stack">
    <header class="row">
      <Button icon="pi pi-times" text rounded aria-label="Close" :disabled="saving" @click="emit('close')" />
      <div>
        <Button v-for="t in (['Expense', 'Income'] as const)" :key="t" :label="t" size="small" :outlined="type !== t" @click="setType(t)" />
      </div>
      <span class="muted">Today</span>
    </header>

    <output class="amount">{{ currencySymbol(account?.currency ?? 'NPR') }} {{ groupAmount(amount) }}</output>
    <Message v-if="error" severity="error">{{ error }}</Message>

    <div class="pad">
      <Button v-for="key in ['1', '2', '3', '4', '5', '6', '7', '8', '9', '.', '0', '⌫']" :key="key" :label="key" severity="secondary" text @click="amount = pressKey(amount, key)" />
    </div>

    <div class="chips" aria-label="Category">
      <Button v-for="c in categories" :key="c.id" :label="c.name" size="small" rounded :outlined="categoryId !== c.id" :aria-pressed="categoryId === c.id" @click="categoryId = c.id" />
    </div>

    <div class="chips" aria-label="Account">
      <Button v-for="a in money.accounts" :key="a.id" :label="a.name" size="small" severity="secondary" :outlined="accountId !== a.id" :aria-pressed="accountId === a.id" @click="accountId = a.id" />
    </div>

    <InputText v-model="note" maxlength="500" placeholder="Note (optional)" aria-label="Note" />
    <Button label="Save" size="large" class="save" :loading="saving" :disabled="saving" @click="save" />
  </div>
</template>

<style scoped>
.amount {
  display: block;
  text-align: center;
  font-size: 2.5rem;
  font-weight: 700;
}

.pad {
  display: grid;
  grid-template-columns: repeat(3, 1fr);
}

.pad :deep(button) {
  height: 3rem;
  font-size: 1.4rem;
}

.chips {
  display: flex;
  flex-wrap: wrap;
  gap: 0.4rem;
  max-height: 32dvh;
  overflow-y: auto;
  flex-shrink: 0;
}

.save {
  position: sticky;
  bottom: calc(0.75rem + env(safe-area-inset-bottom));
}
</style>
