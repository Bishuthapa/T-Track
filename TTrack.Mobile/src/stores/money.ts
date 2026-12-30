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

  async function load() {
    loading.value = true
    try {
      const [a, c, n] = await Promise.all([
        api.get<Account[]>('/accounts'),
        api.get<Category[]>('/categories'),
        api.get<NetWorth>('/accounts/net-worth'),
      ])
      accounts.value = a.data
      categories.value = c.data
      netWorth.value = n.data
      error.value = ''
    } catch (e) {
      error.value = errorText(e)
    } finally {
      loading.value = false
    }
  }

  async function add(entry: SaveEntry) {
    await api.post('/transactions', entry)
    void load() // saved already; this only refreshes balances
  }

  /** Nothing of one person's may stay for the next. */
  function clear() {
    accounts.value = []
    categories.value = []
    netWorth.value = null
    error.value = ''
  }

  return { accounts, categories, netWorth, loading, error, load, add, clear }
})
