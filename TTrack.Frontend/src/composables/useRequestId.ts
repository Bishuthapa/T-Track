/**
 * One id per "add" the person means, so a retry after a lost connection isn't recorded twice.
 * - Same content sent again from the same open form = the same id.
 * - Changed content, or a form opened anew = a new id. Two identical teas on one day are two entries.
 */
export function useRequestId() {
  let attempt = { content: '', id: '' }

  function idFor(content: string): string | undefined {
    // randomUUID is missing on plain-http addresses other than localhost: then there is just no retry protection.
    if (attempt.content !== content) attempt = { content, id: globalThis.crypto?.randomUUID?.() ?? '' }
    return attempt.id || undefined
  }

  /** Call when the form opens and after a successful save. */
  function reset() {
    attempt = { content: '', id: '' }
  }

  return { idFor, reset }
}
