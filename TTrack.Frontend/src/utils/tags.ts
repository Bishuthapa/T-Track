/** "#trip-pokhara, work" -> ['trip-pokhara', 'work']. The server trims and limits them again. */
export function parseTags(text: string): string[] {
  const seen = new Map<string, string>()
  for (const raw of text.split(/[\s,]+/)) {
    const tag = raw.replace(/^#+/, '')
    if (tag && !seen.has(tag.toLowerCase())) seen.set(tag.toLowerCase(), tag)
  }
  return [...seen.values()]
}
