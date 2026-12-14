/**
 * Unit tests for the header control class strings: one shared frame, redesign tokens only.
 */
import { describe, expect, it } from 'vitest'
import {
  HEADER_CONTROL, HEADER_FOCUS, HEADER_ICON_ROW, HEADER_MENU_ROW, HEADER_NAV_ACTIVE, HEADER_NAV_IDLE, HEADER_NAV_ITEM,
} from '~/utils/headerControl'

describe('header control classes', () => {
  it('gives every control the same height, radius and border', () => {
    expect(HEADER_CONTROL).toEqual(expect.stringContaining('h-11 sm:h-10'))
    expect(HEADER_CONTROL).toContain('rounded-[var(--rd-r)]')
    expect(HEADER_CONTROL).toContain('border-rd-line-strong')
    expect(HEADER_NAV_ITEM).toContain('h-9')
  })

  it('draws a keyboard focus ring in light and dark', () => {
    expect(HEADER_FOCUS).toContain('focus-visible:ring-classic-brand')
    expect(HEADER_FOCUS).toContain('dark:focus-visible:ring-classic-brand')
    for (const classes of [HEADER_CONTROL, HEADER_NAV_ITEM, HEADER_MENU_ROW, HEADER_ICON_ROW]) {
      expect(classes).toContain(HEADER_FOCUS)
    }
  })

  it('paints hover and active states from redesign tokens', () => {
    expect(HEADER_CONTROL).toContain('hover:border-rd-accent-edge')
    expect(HEADER_NAV_IDLE).toContain('hover:bg-rd-surface-2')
    expect(HEADER_NAV_ACTIVE).toContain('bg-rd-surface')
    expect(HEADER_NAV_ACTIVE).toContain('text-rd-accent-ink')
  })
})
