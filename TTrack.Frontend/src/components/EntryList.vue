<script setup lang="ts">
import { computed } from 'vue'
import Button from 'primevue/button'
import DualDate from './DualDate.vue'
import MoneyText from './MoneyText.vue'
import type { Entry } from '@/api/types'
import { useEntryActions } from '@/composables/useEntryActions'
import { useMoneyStore } from '@/stores/money'

export interface EntryRow {
  entry: Entry
  /** On one account's page: the effect on that account, and its balance right after. */
  signedAmount?: number
  balance?: number
}

const props = defineProps<{ rows: EntryRow[]; currency?: string }>()
const money = useMoneyStore()
const { deletingId, remove } = useEntryActions()

const days = computed(() => {
  const groups: { date: string; rows: EntryRow[] }[] = []
  for (const row of props.rows) {
    if (groups.at(-1)?.date !== row.entry.date) groups.push({ date: row.entry.date, rows: [] })
    groups.at(-1)!.rows.push(row)
  }
  return groups
})

const ICONS = { Income: 'pi pi-arrow-down-left', Expense: 'pi pi-arrow-up-right', Transfer: 'pi pi-arrow-right-arrow-left', Adjustment: 'pi pi-wrench' }

/** The category's own icon and colour where it has them, else the arrow for the kind of entry. */
function look(e: Entry) {
  const category = money.categories.find((c) => c.id === e.categoryId)
  return { icon: category?.icon ? `pi ${category.icon}` : ICONS[e.type], color: category?.color ?? undefined }
}

function title(e: Entry): string {
  if (e.type === 'Transfer') return `${e.accountName ?? 'Private account'} → ${e.toAccountName ?? 'Private account'}`
  if (e.type === 'Adjustment') return 'Balance correction'
  return e.categoryName ?? e.type
}

function details(e: Entry): string {
  const account = e.type === 'Transfer' ? null : e.accountName
  return [e.payee, e.note, e.tags.map((t) => `#${t}`).join(' '), account, e.addedBy && `added by ${e.addedBy}`].filter(Boolean).join(' · ')
}

function effect(row: EntryRow): { amount: number; tone?: 'in' | 'out' } {
  const e = row.entry
  if (row.signedAmount !== undefined) return { amount: row.signedAmount, tone: row.signedAmount >= 0 ? 'in' : 'out' }
  if (e.type === 'Income' || e.adjustmentDirection === 'Increase') return { amount: e.amount, tone: 'in' }
  if (e.type === 'Expense' || e.adjustmentDirection === 'Decrease') return { amount: -e.amount, tone: 'out' }
  return { amount: e.amount }
}
</script>

<template>
  <div class="entries">
    <section v-for="day in days" :key="day.date">
      <h3><DualDate :date="day.date" inline /></h3>
      <ul>
        <li v-for="row in day.rows" :key="row.entry.id">
          <span class="icon" :class="row.entry.type.toLowerCase()"><i :class="look(row.entry).icon" :style="{ color: look(row.entry).color }" /></span>
          <div class="what">
            <div class="title">{{ title(row.entry) }}</div>
            <div class="details">{{ details(row.entry) }}</div>
          </div>
          <div class="amount">
            <MoneyText :amount="effect(row).amount" :currency="currency ?? row.entry.currency" :tone="effect(row).tone" :sign="!!effect(row).tone" />
            <div v-if="row.balance !== undefined" class="details"><MoneyText :amount="row.balance" :currency="currency ?? row.entry.currency" /></div>
          </div>
          <div class="actions">
            <template v-if="row.entry.canEdit">
              <Button icon="pi pi-pencil" text rounded size="small" severity="secondary" aria-label="Edit entry" @click="money.openEdit(row.entry)" />
              <Button
                icon="pi pi-trash" text rounded size="small" severity="secondary" aria-label="Delete entry"
                :loading="deletingId === row.entry.id" :disabled="deletingId !== null" @click="remove(row.entry)"
              />
            </template>
          </div>
        </li>
      </ul>
    </section>
  </div>
</template>

<style scoped>
h3 {
  margin: 1.25rem 0 0.375rem;
  font-size: 0.875rem;
  font-weight: 600;
}

ul {
  list-style: none;
  margin: 0;
  padding: 0;
  background: var(--p-content-background);
  border: 1px solid var(--p-content-border-color);
  border-radius: var(--tt-radius);
}

li {
  display: grid;
  grid-template-columns: auto minmax(0, 1fr) auto 4.75rem;
  gap: 0.75rem;
  align-items: center;
  padding: 0.625rem 0.75rem;
}

li + li {
  border-top: 1px solid var(--p-content-border-color);
}

.icon {
  display: grid;
  place-items: center;
  width: 2.25rem;
  height: 2.25rem;
  border-radius: 50%;
  background: var(--p-content-hover-background);
  color: var(--p-text-muted-color);
}

.icon.income {
  color: var(--p-green-500);
}

.icon.expense {
  color: var(--p-red-500);
}

.title {
  font-weight: 600;
  overflow-wrap: anywhere;
}

.details {
  font-size: 0.8125rem;
  color: var(--p-text-muted-color);
  overflow-wrap: anywhere;
}

.amount {
  text-align: right;
  font-weight: 600;
}

.amount .details {
  font-weight: 400;
}

.actions {
  display: flex;
  justify-content: flex-end;
}

@media (max-width: 767px) {
  li {
    grid-template-columns: auto minmax(0, 1fr) auto;
    gap: 0.25rem 0.625rem;
  }

  .actions {
    grid-column: 2 / -1;
    margin: -0.25rem -0.5rem -0.375rem 0;
  }

  .actions:empty {
    display: none;
  }
}
</style>
