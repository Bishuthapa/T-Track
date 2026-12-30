<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useToast } from 'primevue/usetoast'
import { useConfirm } from 'primevue/useconfirm'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Select from 'primevue/select'
import SelectButton from 'primevue/selectbutton'
import Skeleton from 'primevue/skeleton'
import Tag from 'primevue/tag'
import ToggleSwitch from 'primevue/toggleswitch'
import { categoriesApi } from '@/api/money'
import type { Category, CategoryKind } from '@/api/types'
import { useForm } from '@/composables/useForm'
import { useAuthStore } from '@/stores/auth'
import { useMoneyStore } from '@/stores/money'
import { parseError } from '@/utils/problem'

const auth = useAuthStore()
const money = useMoneyStore()
const toast = useToast()
const confirm = useConfirm()

const KINDS: { label: string; value: CategoryKind }[] = [
  { label: 'Expense', value: 'Expense' },
  { label: 'Income', value: 'Income' },
]
const kind = ref<CategoryKind>('Expense')
const showArchived = ref(false)
const loading = ref(false)
const loadError = ref('')
const busyRow = ref<number | null>(null) // per-row spinner (CONVENTIONS Rule 9)

const rows = computed(() => money.categories.filter((c) => c.kind === kind.value && (showArchived.value || !c.isArchived)))

async function load() {
  loading.value = true
  loadError.value = ''
  try {
    await money.reloadCategories()
  } catch (e) {
    loadError.value = parseError(e).message
  } finally {
    loading.value = false
  }
}
onMounted(load)

// ---- Add and edit ----
const form = useForm()
const dialogOpen = ref(false)
const editing = ref<Category | null>(null)
const name = ref('')
const parentId = ref<number | null>(null)

/** Only a top-level category can be a parent, and one with subcategories stays at the top (two levels). */
const parents = computed(() => money.categories.filter((c) => c.kind === kind.value && !c.parentId && (!c.isArchived || c.id === editing.value?.parentId) && c.id !== editing.value?.id))
const hasChildren = computed(() => !!editing.value && money.categories.some((c) => c.parentId === editing.value!.id))

function open(category: Category | null, parent: number | null = null) {
  form.clear()
  editing.value = category
  name.value = category?.name ?? ''
  parentId.value = category?.parentId ?? parent
  dialogOpen.value = true
}

async function save() {
  form.clear()
  if (!name.value.trim()) {
    form.errors.name = 'Name is required.'
    return
  }
  const body = { name: name.value.trim(), parentId: parentId.value }
  const ok = await form.submit(async () => {
    if (editing.value) await categoriesApi.update(editing.value.id, body)
    else await categoriesApi.create({ ...body, kind: kind.value })
  })
  if (!ok) return
  dialogOpen.value = false
  toast.add({ severity: 'success', summary: editing.value ? 'Category changed' : 'Category added', life: 2000 })
  await load()
}

// ---- Archive and merge ----
async function act(category: Category, action: () => Promise<unknown>, done: string) {
  busyRow.value = category.id
  try {
    await action()
    toast.add({ severity: 'success', summary: done, life: 2000 })
    await load()
  } catch (e) {
    toast.add({ severity: 'error', summary: 'Not changed', detail: parseError(e).message, life: 5000 })
  } finally {
    busyRow.value = null
  }
}

function archive(category: Category) {
  const subs = money.categories.some((c) => c.parentId === category.id && !c.isArchived)
  confirm.require({
    header: `Archive ${category.name}?`,
    message: `It disappears from the pick lists${subs ? ', with its subcategories' : ''}. Past entries keep it.`,
    acceptLabel: 'Archive',
    rejectLabel: 'Keep',
    accept: () => act(category, () => categoriesApi.archive(category.id), `${category.name} archived`),
  })
}

const unarchive = (c: Category) => act(c, () => categoriesApi.unarchive(c.id), `${c.name} is back`)

const merging = ref<Category | null>(null)
const mergeForm = useForm()
const targetId = ref<number | null>(null)
const targets = computed(() =>
  money.categories
    .filter((c) => c.kind === merging.value?.kind && !c.isArchived && c.id !== merging.value?.id)
    .map((c) => ({ id: c.id, label: c.parentId ? `${money.categories.find((p) => p.id === c.parentId)?.name} › ${c.name}` : c.name })),
)

function openMerge(category: Category) {
  mergeForm.clear()
  targetId.value = null
  merging.value = category
}

async function merge() {
  const source = merging.value!
  mergeForm.clear()
  if (!targetId.value) {
    mergeForm.errors.targetId = 'Pick a category.'
    return
  }
  if (!(await mergeForm.submit(() => categoriesApi.merge(source.id, targetId.value!)))) return
  merging.value = null
  toast.add({ severity: 'success', summary: `${source.name} merged`, life: 2500 })
  await load()
}
</script>

<template>
  <div>
    <div class="bar">
      <SelectButton v-model="kind" :options="KINDS" option-label="label" option-value="value" :allow-empty="false" aria-label="Kind" />
      <label class="toggle"><ToggleSwitch v-model="showArchived" /> Show archived</label>
      <Button label="Add category" icon="pi pi-plus" size="small" class="add" @click="open(null)" />
    </div>

    <Message v-if="loadError" severity="error">{{ loadError }} <Button label="Retry" text size="small" @click="load" /></Message>
    <Skeleton v-else-if="loading && !money.categories.length" height="12rem" />
    <ul v-else class="list">
      <li v-for="c in rows" :key="c.id" :class="{ child: c.parentId, archived: c.isArchived }">
        <span class="name">
          {{ c.name }}
          <Tag v-if="c.isArchived" value="Archived" severity="secondary" />
        </span>
        <span class="muted">{{ c.entryCount || '' }}{{ c.entryCount ? (c.entryCount === 1 ? ' entry' : ' entries') : '' }}</span>
        <span class="actions">
          <Button v-if="!c.parentId && !c.isArchived" icon="pi pi-plus" text rounded size="small" :aria-label="`Add under ${c.name}`" title="Add subcategory" @click="open(null, c.id)" />
          <Button icon="pi pi-pencil" text rounded size="small" :aria-label="`Edit ${c.name}`" title="Edit" @click="open(c)" />
          <Button v-if="auth.isOwner && !c.isProtected && !c.isArchived" icon="pi pi-arrow-right-arrow-left" text rounded size="small" :aria-label="`Merge ${c.name}`" title="Merge into another" @click="openMerge(c)" />
          <Button v-if="c.isArchived" icon="pi pi-replay" text rounded size="small" :loading="busyRow === c.id" :aria-label="`Unarchive ${c.name}`" title="Unarchive" @click="unarchive(c)" />
          <Button v-else-if="!c.isProtected" icon="pi pi-inbox" text rounded size="small" :loading="busyRow === c.id" :aria-label="`Archive ${c.name}`" title="Archive" @click="archive(c)" />
        </span>
      </li>
    </ul>

    <Dialog v-model:visible="dialogOpen" modal :header="editing ? 'Edit category' : 'Add category'" :closable="!form.saving.value" :style="{ width: '24rem' }">
      <form novalidate @submit.prevent="save">
        <Message v-if="form.message.value" severity="error" class="mb">{{ form.message.value }}</Message>
        <div class="field">
          <label for="category-name">Name</label>
          <InputText id="category-name" v-model="name" maxlength="60" autofocus :invalid="!!form.errors.name" @input="form.clear('name')" />
          <small v-if="form.errors.name" class="field-error">{{ form.errors.name }}</small>
        </div>
        <div class="field">
          <label for="category-parent">Inside</label>
          <Select v-model="parentId" input-id="category-parent" :options="parents" option-label="name" option-value="id" placeholder="Top level" show-clear :disabled="hasChildren" :invalid="!!form.errors.parentId" @change="form.clear('parentId')" />
          <small v-if="form.errors.parentId" class="field-error">{{ form.errors.parentId }}</small>
        </div>
        <Button type="submit" label="Save" class="full-width" :loading="form.saving.value" :disabled="form.saving.value" />
      </form>
    </Dialog>

    <Dialog :visible="!!merging" modal :header="`Merge ${merging?.name ?? ''}`" :closable="!mergeForm.saving.value" :style="{ width: '24rem' }" @update:visible="merging = null">
      <form novalidate @submit.prevent="merge">
        <p class="muted">Every entry under {{ merging?.name }} and its archived subcategories moves to the category you pick, other members' entries too. {{ merging?.name }} is then archived. This can't be undone.</p>
        <Message v-if="mergeForm.message.value" severity="error" class="mb">{{ mergeForm.message.value }}</Message>
        <div class="field">
          <label for="category-target">Move to</label>
          <Select v-model="targetId" input-id="category-target" :options="targets" option-label="label" option-value="id" filter :invalid="!!mergeForm.errors.targetId" @change="mergeForm.clear('targetId')" />
          <small v-if="mergeForm.errors.targetId" class="field-error">{{ mergeForm.errors.targetId }}</small>
        </div>
        <Button type="submit" label="Merge" severity="danger" class="full-width" :loading="mergeForm.saving.value" :disabled="mergeForm.saving.value" />
      </form>
    </Dialog>
  </div>
</template>

<style scoped>
.bar {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 1rem;
  margin-bottom: 1rem;
}

.toggle {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  font-size: 0.875rem;
}

.add {
  margin-left: auto;
}

.list {
  list-style: none;
  margin: 0;
  padding: 0;
}

li {
  display: flex;
  align-items: center;
  gap: 0.75rem;
  padding: 0.25rem 0;
  border-bottom: 1px solid var(--p-content-border-color);
}

li.child .name {
  padding-left: 1.5rem;
}

li:not(.child) .name {
  font-weight: 600;
}

.name {
  flex: 1;
  min-width: 0;
  overflow-wrap: anywhere;
}

.archived .name {
  color: var(--p-text-muted-color);
}

.actions {
  display: flex;
}

.mb {
  margin-bottom: 0.75rem;
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}
</style>
