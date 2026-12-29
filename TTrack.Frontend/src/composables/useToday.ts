import { onScopeDispose, shallowRef, type ShallowRef } from 'vue'
import { toYmd } from '@/utils/dates'

/**
 * Today's date, kept current on a page that stays open past midnight. Changes at most once a day, so a page can
 * reload its "this month" figures by watching it.
 */
export function useToday(): Readonly<ShallowRef<Date>> {
  const today = shallowRef(new Date())
  const check = () => {
    const now = new Date()
    if (toYmd(now) !== toYmd(today.value)) today.value = now
  }
  const timer = setInterval(check, 60_000)
  document.addEventListener('visibilitychange', check) // timers sleep with the phone
  onScopeDispose(() => {
    clearInterval(timer)
    document.removeEventListener('visibilitychange', check)
  })
  return today
}
