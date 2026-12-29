<script setup lang="ts">
import Button from 'primevue/button'
import ConfirmDialog from 'primevue/confirmdialog'
import Toast from 'primevue/toast'
import { useToast } from 'primevue/usetoast'
import { useMoneyStore } from '@/stores/money'
import { parseError } from '@/utils/problem'

const money = useMoneyStore()
const toast = useToast()

/** Undo for a deleted entry (TRANSACTIONS D7). It lives here so it survives moving to another page. */
async function undo(id: number, close: () => void) {
  close()
  try {
    await money.restoreEntry(id)
    toast.add({ severity: 'success', summary: 'Entry is back', life: 2000 })
  } catch (e) {
    toast.add({ severity: 'error', summary: 'Could not undo', detail: parseError(e).message, life: 5000 })
  }
}
</script>

<template>
  <Toast position="top-right" />
  <Toast position="bottom-center" group="undo">
    <template #container="{ message, closeCallback }">
      <div class="undo">
        <span>{{ message.summary }}</span>
        <Button label="Undo" size="small" text @click="undo(message.detail.id, closeCallback)" />
      </div>
    </template>
  </Toast>
  <ConfirmDialog />
  <RouterView />
</template>

<style scoped>
.undo {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 0.5rem 0.5rem 0.5rem 1rem;
}
</style>
