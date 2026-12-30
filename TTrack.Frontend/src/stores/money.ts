import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { accountsApi, categoriesApi, entriesApi } from '@/api/money'
import { onSessionChange } from '@/api/client'
import type { Account, Category, CategoryKind, Entry, SaveAccount, SaveEntry } from '@/api/types'
import { parseError } from '@/utils/problem'

const LAST_ACCOUNT = 'ttrack.lastAccount'

/**
 * Accounts and categories every money screen needs, the one shared entry dialog, and `revision`: it goes up after
 * every change, and screens watch it to reload — so balances on screen are always the server's.
 */
export const useMoneyStore = defineStore('money', () => {
  const accounts = ref<Account[]>([])
  const categories = ref<Category[]>([])
  const loaded = ref(false)
  /** Why the lists couldn't be loaded. Screens that need them show it with a Retry that calls load(). */
  const loadError = ref('')
  const revision = ref(0)

  const dialogOpen = ref(false)
  const editing = ref<Entry | null>(null)
  const presetAccountId = ref<number | null>(null)

  onSessionChange((auth) => {
    if (auth) return
    // Someone else may sign in on this device: nothing of mine may stay in memory, nor arrive late (see load).
    latest++
    sessions++
    loadError.value = ''
    accounts.value = []
    categories.value = []
    loaded.value = false
    dialogOpen.value = false
    editing.value = null
  })

  let latest = 0
  let sessions = 0
  let categoryRequest = 0 // load() and reloadCategories() both fetch them: the newest request wins
  /**
   * Never throws; a failure goes to loadError. Only the newest request may write: a slower, older answer is out of
   * date, and one from before a sign-out belongs to somebody else.
   */
  async function load() {
    const mine = ++latest
    const request = ++categoryRequest
    try {
      // Categories every time too: someone else, or another device, may have added or merged one.
      const [a, c] = await Promise.all([accountsApi.list(), categoriesApi.list()])
      if (mine !== latest) return
      accounts.value = a
      if (request === categoryRequest) categories.value = c
      loaded.value = true
      loadError.value = ''
    } catch (e) {
      if (mine === latest) loadError.value = parseError(e).message
    }
  }

  async function changed() {
    revision.value++
    await load() // the change itself is saved, whatever this reload does
  }

  /** After categories change, and when their settings tab opens. Entries may have moved, so screens reload too. */
  async function reloadCategories() {
    const session = sessions
    const request = ++categoryRequest
    const list = await categoriesApi.list()
    if (session !== sessions) return // answered after a sign-out
    if (request === categoryRequest) categories.value = list
    revision.value++
  }

  function openNew(accountId: number | null = null) {
    editing.value = null
    presetAccountId.value = accountId
    dialogOpen.value = true
  }

  function openEdit(entry: Entry) {
    editing.value = entry
    presetAccountId.value = null
    dialogOpen.value = true
  }

  async function saveEntry(body: SaveEntry, id?: number) {
    if (id) await entriesApi.update(id, body)
    else await entriesApi.create(body)
    rememberAccount(body.accountId)
    await changed()
  }

  async function removeEntry(id: number) {
    await entriesApi.remove(id)
    await changed()
  }

  async function restoreEntry(id: number) {
    await entriesApi.restore(id)
    await changed()
  }

  async function saveAccount(body: SaveAccount, id?: number) {
    const saved = id ? await accountsApi.update(id, body) : await accountsApi.create(body)
    await changed()
    return saved
  }

  async function archiveAccount(id: number, adjustToZero: boolean) {
    await accountsApi.archive(id, adjustToZero)
    await changed()
  }

  async function unarchiveAccount(id: number) {
    await accountsApi.unarchive(id)
    await changed()
  }

  async function removeAccount(id: number) {
    await accountsApi.remove(id)
    await changed()
  }

  /**
   * Categories of one kind with their parent's name, for pick lists. Archived ones are left out, except `keep`: the one
   * an entry already has, or 'all' for filtering past entries.
   */
  function categoryOptions(kind: CategoryKind, keep: number | 'all' | null = null) {
    const names = new Map(categories.value.map((c) => [c.id, c.name]))
    return categories.value
      .filter((c) => c.kind === kind && (!c.isArchived || keep === 'all' || keep === c.id))
      .map((c) => ({ id: c.id, name: c.isArchived ? `${c.name} (archived)` : c.name, parent: c.parentId ? (names.get(c.parentId) ?? '') : '' }))
  }

  /** The account to start a new entry with: the one last used on this device, else the first. */
  const defaultAccountId = computed(() => {
    let last: number | null = null
    try {
      last = Number(localStorage.getItem(LAST_ACCOUNT)) || null
    } catch {
      // storage blocked: just use the first account
    }
    return accounts.value.find((a) => a.id === last)?.id ?? accounts.value[0]?.id ?? null
  })

  function rememberAccount(id: number) {
    try {
      localStorage.setItem(LAST_ACCOUNT, String(id))
    } catch {
      // storage blocked: a convenience only
    }
  }

  return {
    accounts, categories, loaded, loadError, revision, dialogOpen, editing, presetAccountId, defaultAccountId,
    load, changed, reloadCategories, openNew, openEdit, saveEntry, removeEntry, restoreEntry, saveAccount, archiveAccount, unarchiveAccount, removeAccount, categoryOptions,
  }
})
