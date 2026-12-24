/**
 * Tests for rendering a date the API sent.
 *
 * The two cases that matter most are a full backend timestamp
 * (`2026-09-08T08:19:37.756135+00:00`), which must never print verbatim, and an empty
 * registration date, which must never print nothing at all. Both are asserted against values in
 * the exact shape the backend sends.
 *
 * The timezone case is the one a reader is most likely to think is over-cautious. It is not:
 * the suite runs under whatever `TZ` the machine has, so it asserts the *day* survives rather
 * than asserting a fixed string, and forces a westerly zone for the one case where a naive
 * implementation is provably wrong.
 *
 * Locale is always passed explicitly here. Outside a Nuxt render `useNuxtApp()` throws and the
 * util falls back to `en`, which is itself asserted, because that fallback is what keeps the
 * util callable from a test at all.
 *
 * @module tests/utils/formatDate.test
 */

import { describe, expect, it } from 'vitest'
import { EMPTY_DATE, formatDate, formatDateTime, formatLongDate, formatMonthName, formatShortMonth, formatTime } from '~/utils/formatDate'

/** Every language the portal ships. */
const SHIPPED_LOCALES = ['en', 'ru', 'hy', 'de', 'es', 'fr']

/** The renewal date production served for service 16, microseconds and offset included. */
const PRODUCTION_NEXT_DUE = '2026-09-08T08:19:37.756135+00:00'

describe('formatDate', () => {
  it('renders the production next-due-date as a date instead of a raw timestamp', () => {
    const rendered = formatDate(PRODUCTION_NEXT_DUE, 'en')

    expect(rendered).toBe('Sep 8, 2026')
    // No ISO punctuation, no microseconds, no offset.
    expect(rendered).not.toContain('T')
    expect(rendered).not.toContain('756135')
    expect(rendered).not.toContain('+00:00')
  })

  it('renders an absent date as the em dash, not as Invalid Date', () => {
    // A service that is not active yet has no renewal date (`nextRenewalAt: null`), so this
    // path is live on the service pages, not a defensive hypothetical.
    for (const absent of ['', null, undefined]) {
      expect(formatDate(absent, 'en')).toBe(EMPTY_DATE)
    }
  })

  it('renders an unparseable value as the em dash rather than echoing it', () => {
    const rendered = formatDate('not a date at all', 'en')

    expect(rendered).toBe(EMPTY_DATE)
    expect(rendered).not.toContain('Invalid')
    expect(rendered).not.toContain('not a date')
  })

  it('treats the zero-date sentinels as absent', () => {
    // MySQL's `0000-00-00` and .NET's `default(DateTime)`. The guard lives in this util, not in
    // per-page checks.
    expect(formatDate('0000-00-00', 'en')).toBe(EMPTY_DATE)
    expect(formatDate('0001-01-01T00:00:00Z', 'en')).toBe(EMPTY_DATE)
  })

  it('keeps the calendar day the backend wrote, in a timezone that would shift it', () => {
    const original = process.env.TZ
    // UTC-11. `new Date('2026-09-08')` is UTC midnight, so a naive implementation renders the
    // 7th here: a renewal date a day early on the screen a customer pays from.
    process.env.TZ = 'Pacific/Pago_Pago'
    try {
      expect(formatDate('2026-09-08', 'en')).toBe('Sep 8, 2026')
      expect(formatDate(PRODUCTION_NEXT_DUE, 'en')).toBe('Sep 8, 2026')
    }
    finally {
      process.env.TZ = original
    }
  })

  it('formats in the language the visitor is reading', () => {
    // Not asserting exact punctuation: date-fns may reword a locale between releases. What
    // must hold is that the languages differ and that hy and fr are not silently English.
    const en = formatDate(PRODUCTION_NEXT_DUE, 'en')
    const ru = formatDate(PRODUCTION_NEXT_DUE, 'ru')
    const hy = formatDate(PRODUCTION_NEXT_DUE, 'hy')
    const fr = formatDate(PRODUCTION_NEXT_DUE, 'fr')

    expect(new Set([en, ru, hy, fr]).size).toBe(4)
    expect(ru).toMatch(/[а-яё]/i)
    expect(hy).toMatch(/[԰-֏]/)
  })

  it('renders Spanish month names for the Spanish portal', () => {
    const es = formatDate('2026-01-08', 'es')

    expect(es).toContain('ene')
    expect(es).not.toBe(formatDate('2026-01-08', 'en'))
  })

  it('renders German month names for the German portal', () => {
    expect(formatDate('2026-03-08', 'de')).toBe('8. März 2026')
    expect(formatDate('2026-03-08', 'de-DE')).toBe('8. März 2026')
  })

  it('accepts a regional tag as well as a bare language code', () => {
    expect(formatDate(PRODUCTION_NEXT_DUE, 'hy-AM')).toBe(formatDate(PRODUCTION_NEXT_DUE, 'hy'))
  })

  it('falls back to English outside a Nuxt render rather than throwing', () => {
    // `useNuxtApp()` does not exist here: it is a Nuxt auto-import. The util must survive
    // that, or no page util is testable and no util is callable from a Nitro route.
    expect(formatDate(PRODUCTION_NEXT_DUE)).toBe(formatDate(PRODUCTION_NEXT_DUE, 'en'))
  })
})

describe('month names in every shipped language', () => {
  it.each(SHIPPED_LOCALES)('gives twelve different short and full months and distinct dates in %s', (locale) => {
    const short = Array.from({ length: 12 }, (_, i) => formatShortMonth(new Date(2027, i, 5), locale))
    const full = Array.from({ length: 12 }, (_, i) => formatMonthName(i, locale))
    const dates = Array.from({ length: 12 }, (_, i) => formatDate(new Date(2027, i, 5), locale))

    expect(new Set(short).size).toBe(12)
    expect(new Set(full).size).toBe(12)
    expect(new Set(dates).size).toBe(12)
  })

  it('does not print the same Armenian month for January and June', () => {
    expect(formatDate('2027-01-24', 'hy')).toBe('24 հունվար, 2027')
    expect(formatDate('2027-06-24', 'hy')).toBe('24 հունիս, 2027')
    expect(formatDate('2027-06-24', 'hy')).not.toBe(formatDate('2027-01-24', 'hy'))
  })
})

describe('formatLongDate', () => {
  it('writes the weekday and the day in English', () => {
    expect(formatLongDate(new Date(2026, 11, 24), 'en', { weekday: true })).toBe('Thursday, December 24')
  })

  it('is localised in every shipped language and never empty', () => {
    const texts = SHIPPED_LOCALES.map(locale => formatLongDate(new Date(2026, 11, 24), locale, { weekday: true }))
    expect(new Set(texts).size).toBe(SHIPPED_LOCALES.length)
    expect(formatLongDate(null, 'en')).toBe(EMPTY_DATE)
  })

  it('appends the year on request', () => {
    expect(formatLongDate(new Date(2026, 11, 24), 'en', { year: true })).toBe('December 24, 2026')
  })
})

describe('formatDateTime', () => {
  it('keeps the clock a calendar date drops', () => {
    const rendered = formatDateTime(PRODUCTION_NEXT_DUE, 'en')

    expect(rendered).toMatch(/Sep 8, 2026/)
    expect(rendered).toMatch(/\d{1,2}:\d{2}/)
    // Seconds and microseconds are deliberately not shown; nothing on these screens is
    // decided at that resolution.
    expect(rendered).not.toContain('756135')
  })

  it('shows the moment in the reader\'s own timezone, unlike a calendar date', () => {
    const original = process.env.TZ
    process.env.TZ = 'Pacific/Pago_Pago'
    try {
      // 08:19 UTC is the previous evening at UTC-11. That is correct for an instant and wrong
      // for a billing day, which is exactly why the two functions are separate.
      expect(formatDateTime(PRODUCTION_NEXT_DUE, 'en')).toMatch(/Sep 7, 2026/)
      expect(formatDate(PRODUCTION_NEXT_DUE, 'en')).toBe('Sep 8, 2026')
    }
    finally {
      process.env.TZ = original
    }
  })

  it('renders an absent or unparseable moment as the em dash', () => {
    expect(formatDateTime(null, 'en')).toBe(EMPTY_DATE)
    expect(formatDateTime('', 'en')).toBe(EMPTY_DATE)
    expect(formatDateTime('yesterday-ish', 'en')).toBe(EMPTY_DATE)
  })
})

describe('formatTime', () => {
  it('renders only the time of day, without the date', () => {
    const rendered = formatTime(new Date(2026, 8, 8, 15, 7), 'en')

    expect(rendered).toMatch(/3:07/)
    expect(rendered).not.toMatch(/2026/)
  })

  it('reads an epoch like a date', () => {
    expect(formatTime(new Date(2026, 8, 8, 15, 7).getTime(), 'en')).toMatch(/3:07/)
  })

  it('renders the empty marker for a missing or unparseable moment', () => {
    expect(formatTime(null, 'en')).toBe(EMPTY_DATE)
    expect(formatTime('yesterday-ish', 'en')).toBe(EMPTY_DATE)
  })
})
