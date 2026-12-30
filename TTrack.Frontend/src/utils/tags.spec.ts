import { describe, expect, it } from 'vitest'
import { parseTags } from './tags'

describe('parseTags', () => {
  it('splits on spaces and commas, drops # and repeats', () => {
    expect(parseTags(' #trip-pokhara, work  Work,,# ')).toEqual(['trip-pokhara', 'work'])
    expect(parseTags('')).toEqual([])
  })
})
