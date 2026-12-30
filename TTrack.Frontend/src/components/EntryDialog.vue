<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { useToast } from 'primevue/usetoast'
import AutoComplete from 'primevue/autocomplete'
import Button from 'primevue/button'
import DatePicker from 'primevue/datepicker'
import Dialog from 'primevue/dialog'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import SelectButton from 'primevue/selectbutton'
import DualDate from './DualDate.vue'
import { entriesApi, tagsApi } from '@/api/money'
import type { AdjustmentDirection, PayeeSuggestion, SaveEntry, TransactionType } from '@/api/types'
import { useForm } from '@/composables/useForm'
import { useRequestId } from '@/composables/useRequestId'
import { useMoneyStore } from '@/stores/money'
import { fromYmd, toYmd } from '@/utils/dates'
import { currencySymbol } from '@/utils/money'
import { parseTags } from '@/utils/tags'

/**
 * The one form for adding and changing entries, built for the keyboard: amount has focus, Tab to category, type a few
 * letters, Enter picks, Enter saves. Shift+Enter saves and starts another.
 */
const money = useMoneyStore()
const toast = useToast()
const { errors, message, saving, clear, submit } = useForm()
const requestId = useRequestId()

interface Form {
  type: TransactionType
  date: Date
  amount: number | null
  accountId: number | null
  toAccountId: number | null
  toAmount: number | null
  categoryId: number | null
  payee: string
  note: string
  adjustmentDirection: AdjustmentDirection
  feeAmount: number | null
  tags: string
}

const form = ref<Form>(blank())
const TYPES = [
  { label: 'Expense', value: 'Expense' },
  { label: 'Income', value: 'Income' },
  { label: 'Transfer', value: 'Transfer' },
  { label: 'Correct', value: 'Adjustment' },
]
const DIRECTIONS = [
  { label: 'Balance goes up', value: 'Increase' },
  { label: 'Balance goes down', value: 'Decrease' },
]

function blank(): Form {
  return {
    type: 'Expense', date: new Date(), amount: null, accountId: null, toAccountId: null, toAmount: null,
    categoryId: null, payee: '', note: '', adjustmentDirection: 'Increase', feeAmount: null, tags: '',
  }
}

const hasCategory = computed(() => form.value.type === 'Expense' || form.value.type === 'Income')
const categories = computed(() => money.categoryOptions(form.value.type === 'Income' ? 'Income' : 'Expense', money.editing?.categoryId))
const from = computed(() => money.accounts.find((a) => a.id === form.value.accountId))
const to = computed(() => money.accounts.find((a) => a.id === form.value.toAccountId))
const crossCurrency = computed(() => form.value.type === 'Transfer' && !!from.value && !!to.value && from.value.currency !== to.value.currency)
const symbol = computed(() => currencySymbol(from.value?.currency ?? 'NPR'))

watch(
  () => money.dialogOpen,
  (open) => {
    if (!open) return
    clear()
    requestId.reset()
    void money.load() // the lists below may have changed elsewhere, or an earlier attempt failed
    const e = money.editing
    form.value = e
      ? {
          type: e.type, date: fromYmd(e.date), amount: e.amount, accountId: e.accountId, toAccountId: e.toAccountId, toAmount: e.toAmount,
          categoryId: e.categoryId, payee: e.payee ?? '', note: e.note ?? '',
          adjustmentDirection: e.adjustmentDirection ?? 'Increase', feeAmount: e.feeAmount, tags: e.tags.join(' '),
        }
      : { ...blank(), accountId: money.presetAccountId ?? money.defaultAccountId }
    void tagsApi.list().then((list) => (usedTags.value = list), () => (usedTags.value = [])) // a convenience only
  },
)

// An income category makes no sense on an expense.
watch(categories, (list) => {
  if (form.value.categoryId && !list.some((c) => c.id === form.value.categoryId)) form.value.categoryId = null
})

/**
 * Focus has to land on the amount at once and stay there, or fast typing after N loses digits. PrimeVue's dialog moves
 * focus again when its opening animation ends — to the element with `autofocus`, else to its Close button. So the
 * field carries that attribute, and this dialog has no animation (:pt transition): focus settles once, before anyone
 * can type or press Tab.
 */
function focusAmount() {
  void nextTick(() => document.getElementById('entry-amount')?.focus())
}

// ---- Payee suggestions: my own past entries, with the category used last time ----
const suggestions = ref<PayeeSuggestion[]>([])
async function suggest(event: { query: string }) {
  try {
    suggestions.value = (await entriesApi.payees(event.query)).filter((p) => p.type === form.value.type)
  } catch {
    suggestions.value = [] // a convenience only
  }
}
function pickPayee(p: PayeeSuggestion) {
  form.value.payee = p.name
  // The category used last time may have been archived since.
  if (categories.value.some((c) => c.id === p.categoryId)) form.value.categoryId ??= p.categoryId
}

// ---- Tags: typed freely, the ones used before offered as buttons ----
const usedTags = ref<string[]>([])
const offeredTags = computed(() => {
  const chosen = new Set(parseTags(form.value.tags).map((t) => t.toLowerCase()))
  return usedTags.value.filter((t) => !chosen.has(t.toLowerCase())).slice(0, 8)
})
function addTag(tag: string) {
  form.value.tags = [...parseTags(form.value.tags), tag].join(' ')
  clear('tags')
}

// ---- Saving ----
async function save(another = false) {
  if (saving.value) return
  clear()
  const f = form.value
  if (!f.amount) errors.amount = 'Enter an amount.'
  if (!f.accountId) errors.accountId = 'Pick an account.'
  if (hasCategory.value && !f.categoryId) errors.categoryId = 'Pick a category.'
  if (f.type === 'Transfer' && !f.toAccountId) errors.toAccountId = 'Pick the account the money goes to.'
  if (!f.date) errors.date = 'Pick a date.'
  if (Object.keys(errors).length) return

  const body: SaveEntry = {
    type: f.type, date: toYmd(f.date), amount: f.amount!, accountId: f.accountId!,
    toAccountId: f.toAccountId, toAmount: crossCurrency.value ? f.toAmount : null, categoryId: f.categoryId,
    payee: f.payee, note: f.note, adjustmentDirection: f.type === 'Adjustment' ? f.adjustmentDirection : null, feeAmount: f.feeAmount,
    tags: parseTags(f.tags),
  }
  const id = money.editing?.id
  if (!id) body.clientRequestId = requestId.idFor(JSON.stringify(body))
  if (!(await submit(() => money.saveEntry(body, id)))) return

  requestId.reset() // the next entry may be identical on purpose (two teas)
  toast.add({ severity: 'success', summary: id ? 'Entry changed' : 'Entry added', life: 2000 })
  if (another && !id) {
    form.value = { ...blank(), type: f.type, date: f.date, accountId: f.accountId }
    focusAmount()
  } else {
    money.dialogOpen = false
  }
}

// Pick lists use Enter to open; once something is picked, Enter means "save" here.
const listOpen = ref(false)
function enterOnList(event: KeyboardEvent, picked: unknown) {
  if (event.key !== 'Enter' || listOpen.value || !picked) return
  event.preventDefault()
  event.stopPropagation()
  void save(event.shiftKey)
}
</script>

<template>
  <Dialog
    v-model:visible="money.dialogOpen" modal :draggable="false" :header="money.editing ? 'Change entry' : 'Add entry'"
    :style="{ width: '28rem' }" :breakpoints="{ '480px': '96vw' }" :pt="{ transition: { css: false } }"
    :closable="!saving" :close-on-escape="!saving" @show="focusAmount"
  >
    <Message v-if="money.loaded && !money.accounts.length" severity="info">
      Add an account first, then you can record money in it.
      <RouterLink :to="{ name: 'accounts' }" @click="money.dialogOpen = false">Go to accounts</RouterLink>
    </Message>
    <Message v-else-if="!money.loaded && money.loadError" severity="error">
      {{ money.loadError }} <Button label="Retry" text size="small" @click="money.load()" />
    </Message>
    <form v-else novalidate @submit.prevent="save(false)" @keydown.shift.enter.prevent="save(true)">
      <Message v-if="message" severity="error" class="mb">{{ message }}</Message>

      <SelectButton v-model="form.type" :options="TYPES" option-label="label" option-value="value" :allow-empty="false" class="types" aria-label="Kind of entry" />

      <div class="field">
        <label for="entry-amount">{{ crossCurrency ? `Amount sent (${from?.currency})` : 'Amount' }}</label>
        <InputNumber
          v-model="form.amount" input-id="entry-amount" locale="en-IN" :max-fraction-digits="2" :min="0"
          :prefix="`${symbol} `" fluid class="amount" :pt="{ pcInputText: { root: { autofocus: true } } }" :invalid="!!errors.amount" @input="clear('amount')"
        />
        <small v-if="errors.amount" class="field-error">{{ errors.amount }}</small>
      </div>

      <div v-if="form.type === 'Adjustment'" class="field">
        <SelectButton v-model="form.adjustmentDirection" :options="DIRECTIONS" option-label="label" option-value="value" :allow-empty="false" aria-label="Direction" />
        <small class="field-hint">Use this when the real balance and T-Track don't match. It isn't counted as income or spending.</small>
      </div>

      <div v-if="hasCategory" class="field" @keydown.capture="enterOnList($event, form.categoryId)">
        <label for="entry-category">Category</label>
        <Select
          v-model="form.categoryId" label-id="entry-category" :options="categories" option-label="name" option-value="id" placeholder="Type to find…"
          fluid :invalid="!!errors.categoryId" @show="listOpen = true" @hide="listOpen = false" @change="clear('categoryId')"
        >
          <template #option="{ option }">
            <span :class="{ child: option.parent }">{{ option.name }}</span>
          </template>
        </Select>
        <small v-if="errors.categoryId" class="field-error">{{ errors.categoryId }}</small>
      </div>

      <div class="field" @keydown.capture="enterOnList($event, form.accountId)">
        <label for="entry-account">{{ form.type === 'Transfer' ? 'From' : 'Account' }}</label>
        <Select
          v-model="form.accountId" label-id="entry-account" :options="money.accounts" option-label="name" option-value="id" fluid
          :invalid="!!errors.accountId" @show="listOpen = true" @hide="listOpen = false" @change="clear('accountId')"
        />
        <small v-if="errors.accountId" class="field-error">{{ errors.accountId }}</small>
      </div>

      <template v-if="form.type === 'Transfer'">
        <div class="field" @keydown.capture="enterOnList($event, form.toAccountId)">
          <label for="entry-to">To</label>
          <Select
            v-model="form.toAccountId" label-id="entry-to" :options="money.accounts.filter((a) => a.id !== form.accountId)" option-label="name" option-value="id"
            fluid :invalid="!!errors.toAccountId" @show="listOpen = true" @hide="listOpen = false" @change="clear('toAccountId')"
          />
          <small v-if="errors.toAccountId" class="field-error">{{ errors.toAccountId }}</small>
        </div>
        <div v-if="crossCurrency" class="field">
          <label for="entry-to-amount">Amount received ({{ to?.currency }})</label>
          <InputNumber v-model="form.toAmount" input-id="entry-to-amount" locale="en-IN" :max-fraction-digits="2" :min="0" fluid :invalid="!!errors.toAmount" @input="clear('toAmount')" />
          <small v-if="errors.toAmount" class="field-error">{{ errors.toAmount }}</small>
        </div>
        <div class="field">
          <label for="entry-fee">Fee (optional)</label>
          <InputNumber v-model="form.feeAmount" input-id="entry-fee" locale="en-IN" :max-fraction-digits="2" :min="0" fluid :invalid="!!errors.feeAmount" @input="clear('feeAmount')" />
          <small v-if="errors.feeAmount" class="field-error">{{ errors.feeAmount }}</small>
          <small v-else class="field-hint">Taken from {{ from?.name ?? 'the first account' }} and recorded as "Bank &amp; wallet fees".</small>
        </div>
      </template>

      <div class="field">
        <label for="entry-date">Date</label>
        <DatePicker v-model="form.date" input-id="entry-date" date-format="d M yy" show-icon fluid :invalid="!!errors.date" @update:model-value="clear('date')" />
        <small v-if="errors.date" class="field-error">{{ errors.date }}</small>
        <small v-else-if="form.date" class="field-hint"><DualDate :date="form.date" display="BS" /></small>
      </div>

      <div v-if="hasCategory" class="field">
        <label for="entry-payee">{{ form.type === 'Income' ? 'From (optional)' : 'Paid to (optional)' }}</label>
        <AutoComplete
          v-model="form.payee" input-id="entry-payee" :suggestions="suggestions" option-label="name" :invalid="!!errors.payee" fluid
          @complete="suggest" @option-select="pickPayee($event.value)" @update:model-value="clear('payee')"
        />
        <small v-if="errors.payee" class="field-error">{{ errors.payee }}</small>
      </div>

      <div class="field">
        <label for="entry-note">Note (optional)</label>
        <InputText id="entry-note" v-model="form.note" maxlength="500" :invalid="!!errors.note" @input="clear('note')" />
        <small v-if="errors.note" class="field-error">{{ errors.note }}</small>
      </div>

      <div class="field">
        <label for="entry-tags">Tags (optional)</label>
        <InputText id="entry-tags" v-model="form.tags" placeholder="trip-pokhara work" autocapitalize="off" :invalid="!!errors.tags" @input="clear('tags')" />
        <small v-if="errors.tags" class="field-error">{{ errors.tags }}</small>
        <div v-if="offeredTags.length" class="tag-offers">
          <Button v-for="t in offeredTags" :key="t" type="button" :label="`#${t}`" size="small" severity="secondary" outlined rounded @click="addTag(t)" />
        </div>
      </div>

      <div class="buttons">
        <Button v-if="!money.editing" type="button" label="Save and add another" text :disabled="saving" @click="save(true)" />
        <Button type="submit" label="Save" :loading="saving" :disabled="saving" />
      </div>
    </form>
  </Dialog>
</template>

<style scoped>
.mb {
  margin-bottom: 1rem;
}

.types {
  display: flex;
  margin-bottom: 1rem;
}

.types :deep(.p-togglebutton) {
  flex: 1;
}

.amount :deep(input) {
  font-size: 1.5rem;
  font-weight: 700;
}

.child {
  padding-left: 1rem;
}

.tag-offers {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem;
  margin-top: 0.375rem;
}

.buttons {
  display: flex;
  justify-content: flex-end;
  gap: 0.5rem;
}
</style>
