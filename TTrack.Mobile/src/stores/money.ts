import { defineStore } from 'pinia'
import { ref } from 'vue'
import type { Account, Category, NetWorth, SaveEntry } from '@web/api/types'
import { api } from '@/api/client'
import { errorText } from '@/api/errors'

export const useMoney = defineStore('money', () => {
  const accounts = ref<Account[]>([])
  const categories = ref<Category[]>([])
  const netWorth = ref<NetWorth | null>(null)
  const loading = ref(false)
  const error = ref('')

  // Only the newest request may write: a slow answer must not bring back old figures, or the last person's.
  let latest = 0

  async function load() {
    const mine = ++latest
    loading.value = true
    try {
      const [a, c, n] = await Promise.all([
        api.get<Account[]>('/accounts'),
        api.get<Category[]>('/categories'),
        api.get<NetWorth>('/accounts/net-worth'),
      ])
      if (mine !== latest) return
      accounts.value = a.data
      categories.value = c.data
      netWorth.value = n.data
      error.value = ''
    } catch (e) {
      if (mine === latest) error.value = errorText(e)
    } finally {
      if (mine === latest) loading.value = false
    }
  }

  /** True while an entry is on its way: quick-add must stay open to show how it went. */
  const saving = ref(false)

  async function add(entry: SaveEntry) {
    saving.value = true
    try {
      await api.post('/transactions', entry)
    } finally {
      saving.value = false
    }
    void load() // saved already; this only refreshes balances
  }

  /** Nothing of one person's may stay for the next. */
  function clear() {
    latest++
    loading.value = false
    accounts.value = []
    categories.value = []
    netWorth.value = null
    error.value = ''
  }

  return { accounts, categories, netWorth, loading, saving, error, load, add, clear }
})
