import { ref } from 'vue'
import { useToast } from 'primevue/usetoast'
import type { Entry } from '@/api/types'
import { useMoneyStore } from '@/stores/money'
import { parseError } from '@/utils/problem'

/** Delete with a 10-second undo (TRANSACTIONS D7). The undo toast itself lives in App.vue. */
export function useEntryActions() {
  const money = useMoneyStore()
  const toast = useToast()
  const deletingId = ref<number | null>(null)

  async function remove(entry: Entry) {
    deletingId.value = entry.id
    try {
      await money.removeEntry(entry.id)
      toast.add({ group: 'undo', severity: 'secondary', summary: 'Entry deleted', detail: { id: entry.id }, life: 10_000 })
    } catch (e) {
      toast.add({ severity: 'error', summary: 'Not deleted', detail: parseError(e).message, life: 5000 })
    } finally {
      deletingId.value = null
    }
  }

  return { deletingId, remove }
}
