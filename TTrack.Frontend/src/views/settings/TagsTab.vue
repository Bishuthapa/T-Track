<script setup lang="ts">
import { ref, watch } from 'vue'
import { useToast } from 'primevue/usetoast'
import { useConfirm } from 'primevue/useconfirm'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import Skeleton from 'primevue/skeleton'
import { tagsApi } from '@/api/money'
import { useForm } from '@/composables/useForm'
import { useMoneyStore } from '@/stores/money'
import { parseError } from '@/utils/problem'

const money = useMoneyStore()
const toast = useToast()
const confirm = useConfirm()

const tags = ref<string[]>([])
const loading = ref(true)
const loadError = ref('')
const busy = ref<string | null>(null)

let latest = 0
async function load() {
  const mine = ++latest
  loadError.value = ''
  try {
    const list = await tagsApi.list()
    if (mine === latest) tags.value = list
  } catch (e) {
    if (mine === latest) loadError.value = parseError(e).message
  } finally {
    if (mine === latest) loading.value = false
  }
}
// Settings builds every tab at once: without this, a tag added later would be missing here.
watch(() => money.revision, load, { immediate: true })

const form = useForm()
const renaming = ref<string | null>(null)
const newName = ref('')

function openRename(tag: string) {
  form.clear()
  newName.value = tag
  renaming.value = tag
}

async function rename() {
  form.clear()
  if (!(await form.submit(() => tagsApi.rename(renaming.value!, newName.value.trim())))) return
  renaming.value = null
  toast.add({ severity: 'success', summary: 'Tag renamed', life: 2000 })
  await money.changed() // entries elsewhere show the old name until they reload; this list too
}

function remove(tag: string) {
  confirm.require({
    header: `Delete #${tag}?`,
    message: 'The tag comes off every entry you can see in full, other members’ shared entries too. The entries stay.',
    acceptLabel: 'Delete',
    rejectLabel: 'Keep',
    accept: async () => {
      busy.value = tag
      try {
        await tagsApi.remove(tag)
        toast.add({ severity: 'success', summary: 'Tag deleted', life: 2000 })
        await money.changed()
      } catch (e) {
        toast.add({ severity: 'error', summary: 'Not deleted', detail: parseError(e).message, life: 5000 })
      } finally {
        busy.value = null
      }
    },
  })
}
</script>

<template>
  <div>
    <Message v-if="loadError" severity="error">{{ loadError }} <Button label="Retry" text size="small" @click="load" /></Message>
    <Skeleton v-else-if="loading" height="8rem" />
    <p v-else-if="!tags.length" class="muted">No tags yet. Add one while recording an entry.</p>
    <ul v-else>
      <li v-for="t in tags" :key="t">
        <span class="name">#{{ t }}</span>
        <Button icon="pi pi-pencil" text rounded size="small" :aria-label="`Rename ${t}`" title="Rename" @click="openRename(t)" />
        <Button icon="pi pi-trash" text rounded size="small" :loading="busy === t" :aria-label="`Delete ${t}`" title="Delete" @click="remove(t)" />
      </li>
    </ul>

    <Dialog :visible="renaming !== null" modal :header="`Rename #${renaming ?? ''}`" :closable="!form.saving.value" :style="{ width: '24rem' }" @update:visible="renaming = null">
      <form novalidate @submit.prevent="rename">
        <p class="muted">Changes every entry you can see in full. A name already in use merges the two.</p>
        <Message v-if="form.message.value" severity="error" class="mb">{{ form.message.value }}</Message>
        <div class="field">
          <label for="tag-name">New name</label>
          <InputText id="tag-name" v-model="newName" maxlength="31" autofocus :invalid="!!form.errors.newName" @input="form.clear('newName')" />
          <small v-if="form.errors.newName" class="field-error">{{ form.errors.newName }}</small>
        </div>
        <Button type="submit" label="Save" class="full-width" :loading="form.saving.value" :disabled="form.saving.value" />
      </form>
    </Dialog>
  </div>
</template>

<style scoped>
ul {
  list-style: none;
  margin: 0;
  padding: 0;
}

li {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  padding: 0.25rem 0;
  border-bottom: 1px solid var(--p-content-border-color);
}

.name {
  flex: 1;
  min-width: 0;
  overflow-wrap: anywhere;
}

.mb {
  margin-bottom: 0.75rem;
}

.muted {
  color: var(--p-text-muted-color);
  font-size: 0.875rem;
}
</style>
