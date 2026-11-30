import { reactive, ref } from 'vue'
import { parseError } from '@/utils/problem'

/**
 * Form state per CONVENTIONS Rule 9 (BISage pattern): one `errors` object per form, server field errors mapped onto
 * the same keys, its own `saving` flag (never a shared global one), reset on failure.
 */
export function useForm() {
  const errors = reactive<Record<string, string>>({})
  const message = ref('')
  const saving = ref(false)

  function clear(field?: string) {
    if (field) delete errors[field]
    else {
      Object.keys(errors).forEach((k) => delete errors[k])
      message.value = ''
    }
  }

  /** Runs `action` with the spinner on; on failure shows field errors + message and returns false. */
  async function submit(action: () => Promise<unknown>): Promise<boolean> {
    clear()
    saving.value = true
    try {
      await action()
      return true
    } catch (e) {
      const parsed = parseError(e)
      Object.assign(errors, parsed.fields)
      message.value = parsed.message
      return false
    } finally {
      saving.value = false
    }
  }

  return { errors, message, saving, clear, submit }
}
