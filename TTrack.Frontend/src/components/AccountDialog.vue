<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useConfirm } from 'primevue/useconfirm'
import { useToast } from 'primevue/usetoast'
import Button from 'primevue/button'
import DatePicker from 'primevue/datepicker'
import Dialog from 'primevue/dialog'
import InputNumber from 'primevue/inputnumber'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import SelectButton from 'primevue/selectbutton'
import ToggleSwitch from 'primevue/toggleswitch'
import DualDate from './DualDate.vue'
import type { Account, AccountType, SaveAccount, Visibility } from '@/api/types'
import { useForm } from '@/composables/useForm'
import { useMoneyStore } from '@/stores/money'
import { ACCOUNT_TYPES, accountType } from '@/utils/accountTypes'
import { fromYmd, toYmd } from '@/utils/dates'

const open = defineModel<boolean>('open', { required: true })
const props = defineProps<{ account?: Account | null; homeCurrency: string }>()

const money = useMoneyStore()
const toast = useToast()
const confirm = useConfirm()
const { errors, message, saving, clear, submit } = useForm()

const form = ref(initial())
const owed = computed(() => accountType(form.value.type).owed)

function initial() {
  const a = props.account
  const type: AccountType = a?.type ?? 'Cash'
  return {
    name: a?.name ?? '',
    type,
    institution: a?.institution ?? '',
    currency: a?.currency ?? props.homeCurrency,
    /** As typed: for a card or loan this is what is OWED, so the sign is flipped when saving. */
    opening: a ? (accountType(type).owed && a.openingBalance !== 0 ? -a.openingBalance : a.openingBalance) : 0,
    openingDate: a ? fromYmd(a.openingDate) : new Date(),
    includeInNetWorth: a?.includeInNetWorth ?? true,
    visibility: (a?.visibility ?? 'Private') as Visibility, // always private to start (ACCOUNTS D6)
  }
}

watch(open, (isOpen) => {
  if (!isOpen) return
  clear()
  form.value = initial()
})

const VISIBILITY = [
  { label: 'Only me', value: 'Private' },
  { label: 'Whole family', value: 'Shared' },
]

async function save(confirmShare = false) {
  clear()
  const f = form.value
  if (!f.name.trim()) errors.name = 'Name is required.'
  if (!f.openingDate) errors.openingDate = 'Pick a date.'
  if (Object.keys(errors).length) return

  const opening = f.opening ?? 0
  const body: SaveAccount = {
    name: f.name, type: f.type, institution: f.institution, currency: f.currency.trim().toUpperCase(),
    openingBalance: owed.value && opening !== 0 ? -opening : opening,
    openingDate: toYmd(f.openingDate), includeInNetWorth: f.includeInNetWorth, visibility: f.visibility, confirmShare,
  }
  if (await submit(() => money.saveAccount(body, props.account?.id))) {
    toast.add({ severity: 'success', summary: props.account ? 'Account changed' : 'Account added', life: 2500 })
    open.value = false
  } else if (errors.confirmShare) {
    const warning = errors.confirmShare
    clear()
    confirm.require({
      header: 'Show this account to the family?', message: warning, acceptLabel: 'Share it', rejectLabel: 'Keep it private',
      accept: () => save(true),
    })
  }
}
</script>

<template>
  <Dialog v-model:visible="open" modal :draggable="false" :header="account ? 'Change account' : 'Add account'" :style="{ width: '28rem' }" :breakpoints="{ '480px': '96vw' }">
    <form novalidate @submit.prevent="save()">
      <Message v-if="message" severity="error" class="mb">{{ message }}</Message>

      <div class="field">
        <label for="account-type">Kind</label>
        <Select v-model="form.type" label-id="account-type" :options="ACCOUNT_TYPES" option-label="label" option-value="value" fluid />
      </div>
      <div class="field">
        <label for="account-name">Name</label>
        <InputText id="account-name" v-model="form.name" maxlength="100" placeholder="e.g. Pocket cash, NIC Asia savings" autofocus :invalid="!!errors.name" @input="clear('name')" />
        <small v-if="errors.name" class="field-error">{{ errors.name }}</small>
      </div>
      <div v-if="form.type !== 'Cash'" class="field">
        <label for="account-institution">Bank or company (optional)</label>
        <InputText id="account-institution" v-model="form.institution" maxlength="100" />
      </div>
      <div class="two">
        <div class="field">
          <label for="account-opening">{{ owed ? 'How much do you owe?' : 'Balance' }}</label>
          <InputNumber v-model="form.opening" input-id="account-opening" locale="en-IN" :max-fraction-digits="2" fluid :invalid="!!errors.openingBalance" @input="clear('openingBalance')" />
          <small v-if="errors.openingBalance" class="field-error">{{ errors.openingBalance }}</small>
        </div>
        <div class="field">
          <label for="account-currency">Currency</label>
          <InputText id="account-currency" v-model="form.currency" maxlength="3" :invalid="!!errors.currency" @input="clear('currency')" />
          <small v-if="errors.currency" class="field-error">{{ errors.currency }}</small>
        </div>
      </div>
      <div class="field">
        <label for="account-date">On this day</label>
        <DatePicker v-model="form.openingDate" input-id="account-date" date-format="d M yy" show-icon fluid :max-date="new Date()" :invalid="!!errors.openingDate" @update:model-value="clear('openingDate')" />
        <small v-if="errors.openingDate" class="field-error">{{ errors.openingDate }}</small>
        <small v-else class="field-hint"><DualDate v-if="form.openingDate" :date="form.openingDate" display="BS" inline /> · entries start from this day</small>
      </div>
      <div v-if="!account || account.isMine" class="field">
        <label>Who can see it?</label>
        <SelectButton v-model="form.visibility" :options="VISIBILITY" option-label="label" option-value="value" :allow-empty="false" aria-label="Who can see it?" />
        <small v-if="errors.visibility" class="field-error">{{ errors.visibility }}</small>
        <small v-else class="field-hint">{{ form.visibility === 'Private' ? 'Nobody else sees this account, not even the household owner.' : 'Everyone in the family sees it and can record in it.' }}</small>
      </div>
      <div class="field switch">
        <ToggleSwitch v-model="form.includeInNetWorth" input-id="account-worth" />
        <label for="account-worth">Count it in net worth</label>
      </div>
      <Button type="submit" label="Save" class="full-width" :loading="saving" :disabled="saving" />
    </form>
  </Dialog>
</template>

<style scoped>
.mb {
  margin-bottom: 1rem;
}

.two {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 6rem;
  gap: 0.75rem;
}

.switch {
  flex-direction: row;
  align-items: center;
  gap: 0.75rem;
}

.switch > label {
  font-weight: 400;
}
</style>
