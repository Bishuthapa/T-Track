<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import Button from 'primevue/button'
import Checkbox from 'primevue/checkbox'
import Dialog from 'primevue/dialog'
import InputNumber from 'primevue/inputnumber'
import Message from 'primevue/message'
import Select from 'primevue/select'
import { budgetsApi } from '@/api/money'
import { useForm } from '@/composables/useForm'
import { useMoneyStore } from '@/stores/money'
import type { Budget, BudgetScope } from '@/api/types'

const props = defineProps<{ budget: Budget | null; scope: BudgetScope }>()
const open = defineModel<boolean>('open', { required: true })
const emit = defineEmits<{ saved: [] }>()
const money = useMoneyStore()
const form = useForm()

interface Line {
  key: number
  categoryId: number | null
  limit: number | null
  rollover: boolean
}

const cap = ref<number | null>(null)
const lines = ref<Line[]>([])
/** Set by the first save attempt, so untouched lines aren't marked while being filled in. */
const checked = ref(false)
let nextKey = 0
const blank = (): Line => ({ key: ++nextKey, categoryId: null, limit: null, rollover: false })
/** Which budget the fields were filled from. The page behind may reload, e.g. when a new month starts. */
let target: { from: string; scope: BudgetScope }

watch(open, (now) => {
  if (!now) return
  form.clear()
  checked.value = false
  target = { from: props.budget!.from, scope: props.scope }
  cap.value = props.budget?.cap ?? null
  lines.value = (props.budget?.lines ?? []).map((l) => ({ key: ++nextKey, categoryId: l.categoryId, limit: l.limit, rollover: l.rollover }))
  if (!lines.value.length) lines.value.push(blank())
})

/** Expense categories, subcategories named with their parent; archived ones only if already on the budget. */
const choices = computed(() => {
  const used = new Set(props.budget?.lines.map((l) => l.categoryId))
  return money.categories
    .filter((c) => c.kind === 'Expense' && (!c.isArchived || used.has(c.id)))
    .map((c) => {
      const parent = money.categories.find((p) => p.id === c.parentId)
      return { id: c.id, label: parent ? `${parent.name} › ${c.name}` : c.name }
    })
})

/** What is wrong with a line, field by field. A line left wholly empty is simply skipped. */
function problems(line: Line): { category?: string; limit?: string } {
  if (!checked.value || (line.categoryId === null && line.limit === null)) return {}
  const twice = line.categoryId !== null && lines.value.filter((l) => l.categoryId === line.categoryId).length > 1
  return {
    category: line.categoryId === null ? 'Pick a category.' : twice ? 'Listed twice.' : undefined,
    limit: line.limit ? undefined : 'Enter an amount.',
  }
}

async function save() {
  const filled = lines.value.filter((l) => l.categoryId !== null || l.limit !== null)
  form.clear()
  checked.value = true
  if (filled.some((l) => Object.values(problems(l)).some(Boolean))) return
  const body = { cap: cap.value, lines: filled.map((l) => ({ categoryId: l.categoryId!, limit: l.limit!, rollover: l.rollover })) }
  if (!(await form.submit(() => budgetsApi.save(target.from, target.scope, body)))) return
  open.value = false
  emit('saved')
}
</script>

<template>
  <Dialog v-model:visible="open" modal :header="budget?.exists ? 'Edit budget' : 'Set a budget'" :closable="!form.saving.value" :style="{ width: '34rem' }">
    <form novalidate @submit.prevent="save">
      <Message v-if="form.message.value && !form.errors.lines" severity="error" class="mb">{{ form.message.value }}</Message>
      <div class="field">
        <label for="budget-cap">Most to spend in the month (optional)</label>
        <InputNumber v-model="cap" input-id="budget-cap" mode="decimal" locale="en-IN" :max-fraction-digits="2" :min="0" :invalid="!!form.errors.cap" fluid @input="form.clear('cap')" />
        <small v-if="form.errors.cap" class="field-error">{{ form.errors.cap }}</small>
      </div>

      <fieldset class="lines">
        <legend>Limits by category</legend>
        <p class="muted">A limit on a category covers its subcategories too.</p>
        <div v-for="(line, i) in lines" :key="line.key" class="line">
          <Select v-model="line.categoryId" :options="choices" option-label="label" option-value="id" filter placeholder="Category" :aria-label="`Category ${i + 1}`" :invalid="!!problems(line).category" class="category" />
          <InputNumber v-model="line.limit" mode="decimal" locale="en-IN" :max-fraction-digits="2" :min="0" placeholder="Limit" :aria-label="`Limit ${i + 1}`" :invalid="!!problems(line).limit" class="limit" fluid />
          <label class="carry" title="Add what is left (or take off what was overspent) to next month">
            <Checkbox v-model="line.rollover" binary /> Carry over
          </label>
          <Button type="button" icon="pi pi-times" text rounded size="small" :aria-label="`Remove line ${i + 1}`" @click="lines.splice(i, 1)" />
          <small v-if="problems(line).category || problems(line).limit" class="field-error line-error">
            {{ [problems(line).category, problems(line).limit].filter(Boolean).join(' ') }}
          </small>
        </div>
        <small v-if="form.errors.lines" class="field-error">{{ form.errors.lines }}</small>
        <Button type="button" label="Add category" icon="pi pi-plus" text size="small" @click="lines.push(blank())" />
      </fieldset>

      <Button type="submit" label="Save budget" class="full-width" :loading="form.saving.value" :disabled="form.saving.value" />
    </form>
  </Dialog>
</template>

<style scoped>
.lines {
  border: 0;
  margin: 0 0 1rem;
  padding: 0;
}

.line {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.5rem;
  margin-bottom: 0.5rem;
}

.category {
  flex: 2 1 12rem;
}

.limit {
  flex: 1 1 7rem;
}

.line-error {
  flex-basis: 100%;
}

.carry {
  display: flex;
  align-items: center;
  gap: 0.25rem;
  font-size: 0.875rem;
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
  margin-top: 0;
}

.mb {
  margin-bottom: 0.75rem;
}
</style>
