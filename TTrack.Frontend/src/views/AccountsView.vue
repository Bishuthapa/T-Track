<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Button from 'primevue/button'
import Message from 'primevue/message'
import SelectButton from 'primevue/selectbutton'
import Skeleton from 'primevue/skeleton'
import Tag from 'primevue/tag'
import ToggleSwitch from 'primevue/toggleswitch'
import AccountDialog from '@/components/AccountDialog.vue'
import MoneyText from '@/components/MoneyText.vue'
import { accountsApi } from '@/api/money'
import type { Account, NetWorth, ReportScope } from '@/api/types'
import { useMoneyStore } from '@/stores/money'
import { usePreferencesStore } from '@/stores/preferences'
import { ACCOUNT_TYPES } from '@/utils/accountTypes'
import { parseError } from '@/utils/problem'

const money = useMoneyStore()
const prefs = usePreferencesStore()

const accounts = ref<Account[] | null>(null)
const worth = ref<NetWorth | null>(null)
const scope = ref<ReportScope>(prefs.settings.defaultReportScope)
const showArchived = ref(false)
const error = ref('')
const adding = ref(false)

const SCOPES = [
  { label: 'Household', value: 'Household' },
  { label: 'Just me', value: 'Me' },
]

const groups = computed(() => {
  const visible = (accounts.value ?? []).filter((a) => scope.value === 'Household' || a.isMine)
  return ACCOUNT_TYPES.map((t) => ({ ...t, items: visible.filter((a) => a.type === t.value) })).filter((g) => g.items.length)
})

let latest = 0
async function load() {
  const mine = ++latest
  error.value = ''
  try {
    const [list, w] = await Promise.all([accountsApi.list(showArchived.value), accountsApi.netWorth(scope.value)])
    if (mine !== latest) return // a newer request is on its way
    accounts.value = list
    worth.value = w
  } catch (e) {
    if (mine === latest) error.value = parseError(e).message
  }
}
watch([scope, showArchived, () => money.revision], load, { immediate: true })
</script>

<template>
  <section>
    <div class="head">
      <h1 class="page-title">Accounts</h1>
      <Button label="Add account" icon="pi pi-plus" :disabled="!worth" @click="adding = true" />
    </div>

    <Message v-if="error" severity="error">{{ error }} <Button label="Retry" text size="small" @click="load" /></Message>
    <Skeleton v-else-if="!accounts || !worth" height="8rem" />

    <template v-else>
      <div class="worth">
        <div>
          <div class="muted">Net worth</div>
          <MoneyText class="big" :amount="worth.total" :currency="worth.currency" tone="balance" />
          <div v-if="worth.owed" class="muted">
            Have <MoneyText :amount="worth.owned" :currency="worth.currency" /> · owe <MoneyText :amount="worth.owed" :currency="worth.currency" />
          </div>
          <div v-for="c in worth.otherCurrencies" :key="c.currency" class="muted">
            plus <MoneyText :amount="c.total" :currency="c.currency" /> (not converted)
          </div>
        </div>
        <SelectButton v-model="scope" :options="SCOPES" option-label="label" option-value="value" :allow-empty="false" aria-label="Whose accounts" />
      </div>

      <p v-if="!groups.length" class="empty">No accounts here yet. Add your pocket cash or your bank account with what's in it today.</p>

      <section v-for="g in groups" :key="g.value">
        <h2>{{ g.plural }}</h2>
        <RouterLink v-for="a in g.items" :key="a.id" :to="{ name: 'account', params: { id: a.id } }" class="account" :class="{ archived: a.isArchived }">
          <i :class="g.icon" />
          <span class="name">
            <strong>{{ a.name }}</strong>
            <span class="muted">
              <i :class="a.visibility === 'Private' ? 'pi pi-lock' : 'pi pi-users'" />
              {{ a.visibility === 'Private' ? 'Only you' : a.isMine ? 'Shared' : `Shared by ${a.ownerName}` }}<template v-if="a.institution"> · {{ a.institution }}</template>
              <Tag v-if="a.isArchived" value="Archived" severity="secondary" />
            </span>
          </span>
          <MoneyText :amount="a.balance" :currency="a.currency" tone="balance" class="balance" />
        </RouterLink>
      </section>

      <label class="toggle"><ToggleSwitch v-model="showArchived" /> Show archived accounts</label>
    </template>

    <AccountDialog v-model:open="adding" :home-currency="worth?.currency ?? 'NPR'" />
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

.worth {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  justify-content: space-between;
  gap: 1rem;
  padding: 1.25rem;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--tt-radius);
}

.big {
  font-size: 2rem;
  font-weight: 700;
  line-height: 1.3;
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}

h2 {
  margin: 1.5rem 0 0.5rem;
  font-size: 1rem;
}

.account {
  display: flex;
  align-items: center;
  gap: 0.875rem;
  padding: 0.875rem 1rem;
  margin-bottom: 0.5rem;
  color: inherit;
  text-decoration: none;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--tt-radius);
}

.account:hover {
  background: var(--p-content-hover-background);
}

.account > i {
  color: var(--p-primary-color);
  font-size: 1.125rem;
}

.archived {
  opacity: 0.65;
}

.name {
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  overflow-wrap: anywhere;
}

.name .muted i {
  font-size: 0.75rem;
}

.balance {
  font-weight: 700;
}

.empty {
  color: var(--p-text-muted-color);
  text-align: center;
  padding: 2rem 1rem;
}

.toggle {
  display: inline-flex;
  align-items: center;
  gap: 0.625rem;
  margin-top: 1rem;
  font-size: 0.875rem;
}
</style>
