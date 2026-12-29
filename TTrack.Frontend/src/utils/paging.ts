/**
 * Where to go when the page just loaded no longer exists: deleting the only entry on the last page leaves it empty.
 * Returns the first row of the last page that has entries, or null when the loaded page is fine.
 */
export function lastPageStart(itemsOnPage: number, total: number, pageSize: number): number | null {
  if (itemsOnPage > 0 || total === 0) return null
  return (Math.ceil(total / pageSize) - 1) * pageSize
}
