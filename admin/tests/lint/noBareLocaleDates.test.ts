/**
 * Guard: no date is written with a bare `toLocaleString()`, `toLocaleDateString()` or `toLocaleTimeString()`.
 * Without a locale argument the browser's own language decides the order of day and month, so the same date reads
 * "12/16/2026" for one staff member and "16/12/2026" for another. Every date in the admin goes through the shared
 * helpers in `lib/format.ts`, which fix the format. This test walks the admin source and fails on a bare call.
 */
import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'
import { describe, expect, it } from 'vitest'

/** The admin root: the folder above `tests/`. */
const ROOT = join(__dirname, '..', '..')

/** The folder holding the admin's application source. */
const SRC = join(ROOT, 'src')

/**
 * A bare locale date call: `toLocaleDateString()` or `toLocaleTimeString()` with no locale (an empty argument list or
 * `undefined`), or `toLocaleString()` called directly on a `new Date(...)`. A plain `toLocaleString()` on a number is
 * not a date and is not matched. The `\s*` lets the call span lines.
 */
const BARE_LOCALE_CALL =
  /new Date\([^()]*\)\s*\.toLocaleString\(\s*(?:undefined\s*)?\)|\.toLocale(?:Date|Time)String\(\s*(?:undefined\s*)?\)/g

/**
 * Lists every `.ts` and `.vue` file under a folder.
 *
 * @param dir - Absolute folder to walk.
 * @returns Absolute paths of the source files found.
 */
const sourceFiles = (dir: string): string[] =>
  readdirSync(dir).flatMap((name) => {
    const path = join(dir, name)
    if (statSync(path).isDirectory()) {
      return sourceFiles(path)
    }
    return name.endsWith('.ts') || name.endsWith('.vue') ? [path] : []
  })

/**
 * Finds the bare locale date calls in one file, one entry per call.
 *
 * @param text - File contents.
 * @param name - The file's path relative to the admin root, for the report.
 * @returns One "file:line: call" entry for each bare call, with the line where the call starts.
 */
const bareCalls = (text: string, name: string): string[] =>
  [...text.matchAll(BARE_LOCALE_CALL)].map((match) => {
    const line = text.slice(0, match.index ?? 0).split('\n').length
    return `${name}:${line}: ${match[0].replace(/\s+/g, ' ').trim()}`
  })

describe('no bare locale date calls', () => {
  it('reads the admin source', () => {
    expect(sourceFiles(SRC).length).toBeGreaterThan(0)
  })

  it('writes every date in the fixed admin format', () => {
    const offending = sourceFiles(SRC).flatMap((path) => bareCalls(readFileSync(path, 'utf8'), relative(ROOT, path)))
    expect(offending).toEqual([])
  })

  it('catches a bare call coming back', () => {
    expect(bareCalls('<td>{{ new Date(x).toLocaleString() }}</td>', 'a.vue')).not.toEqual([])
    expect(bareCalls('const d = new Date(x).toLocaleDateString()', 'a.ts')).not.toEqual([])
    expect(bareCalls('const t = d.toLocaleTimeString()', 'a.ts')).not.toEqual([])
    expect(bareCalls('const t = new Date(x).toLocaleString(\n)', 'a.ts')).not.toEqual([])
    expect(bareCalls('const t = d.toLocaleDateString(undefined)', 'a.ts')).not.toEqual([])
  })

  it('leaves calls that pass a locale, and non-date number formats, alone', () => {
    expect(bareCalls("d.toLocaleDateString('en-GB', { day: '2-digit' })", 'a.ts')).toEqual([])
    expect(bareCalls('const n = count.toLocaleString()', 'a.ts')).toEqual([])
  })
})
