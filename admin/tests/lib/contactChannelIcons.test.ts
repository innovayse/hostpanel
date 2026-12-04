/**
 * Tests for the contact channel icon markup: every generic icon has a drawn form, taken from the shared icon source.
 */
import { describe, expect, it } from 'vitest'
import { CONTACT_CHANNEL_ICON_MARKUP } from '@/lib/contactChannelIcons'
import { CONTACT_CHANNEL_ICONS } from '@/lib/contactChannels'
import { Icon } from '@/lib/icons'
import { svgNodes } from '@/utils/ui/svgIcon'

describe('CONTACT_CHANNEL_ICON_MARKUP', () => {
  it.each(CONTACT_CHANNEL_ICONS)('draws %s as shapes the icon component accepts', (icon) => {
    const markup = CONTACT_CHANNEL_ICON_MARKUP[icon]

    expect(svgNodes(markup).length).toBeGreaterThan(0)
  })

  it('takes every drawing from the shared icon source', () => {
    const shared = new Set<string>(Object.values(Icon))

    for (const markup of Object.values(CONTACT_CHANNEL_ICON_MARKUP)) {
      expect(shared.has(markup)).toBe(true)
    }
  })

  it('gives each icon its own drawing', () => {
    expect(new Set(Object.values(CONTACT_CHANNEL_ICON_MARKUP)).size).toBe(CONTACT_CHANNEL_ICONS.length)
  })
})
