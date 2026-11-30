// Copies the BS calendar table from its single source of truth (TTrack.NepaliCalendar/Data/bs-calendar.json)
// into the frontend. Run after editing the table; the drift tests on both sides fail until you do.
import { copyFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'

const source = fileURLToPath(new URL('../../TTrack.NepaliCalendar/Data/bs-calendar.json', import.meta.url))
const target = fileURLToPath(new URL('../src/utils/bs-calendar.json', import.meta.url))
copyFileSync(source, target)
console.log(`Synced ${source} -> ${target}`)
