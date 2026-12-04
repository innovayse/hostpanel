/**
 * Unit tests for `utils/contactChannels.ts`: the stored list is read defensively, so only entries with a
 * label, a known icon and an https, mailto or tel address ever reach a link.
 *
 * @module tests/utils/contactChannels.test
 */

import { describe, expect, it } from 'vitest'
import { isAllowedChannelUrl, parseContactChannels } from '~/utils/contactChannels'

/**
 * Builds the stored text of a list.
 *
 * @param entries - The entries as a hand-edited row might hold them.
 * @returns The JSON text.
 */
const list = (...entries: unknown[]): string => JSON.stringify(entries)

describe('parseContactChannels', () => {
  it('reads the entries in order, trimmed, with the https ones marked external', () => {
    const channels = parseContactChannels(list(
      { label: ' Chat ', icon: 'chat', url: ' https://chat.example.test/acme ', hint: ' Replies fast ' },
      { label: 'Call', icon: 'phone', url: 'tel:+15550100200' },
      { label: 'Write', icon: 'mail', url: 'MAILTO:hi@example.test' }
    ))

    expect(channels).toEqual([
      { label: 'Chat', icon: 'chat', url: 'https://chat.example.test/acme', hint: 'Replies fast', external: true },
      { label: 'Call', icon: 'phone', url: 'tel:+15550100200', hint: '', external: false },
      { label: 'Write', icon: 'mail', url: 'MAILTO:hi@example.test', hint: '', external: false }
    ])
  })

  it.each([[''], ['not json'], ['{}'], ['"text"'], ['null'], ['42']])('reads %j as no channels', (raw) => {
    expect(parseContactChannels(raw)).toEqual([])
  })

  it('drops an entry that is not usable and keeps the rest', () => {
    const channels = parseContactChannels(list(
      null,
      'text',
      { label: '', icon: 'chat', url: 'https://ok.example.test' },
      { label: 'No icon', icon: 'brand-logo', url: 'https://ok.example.test' },
      { label: 'No url', icon: 'chat' },
      { label: 1, icon: 'chat', url: 'https://ok.example.test' },
      { label: 'Fine', icon: 'globe', url: 'https://ok.example.test' }
    ))

    expect(channels.map(channel => channel.label)).toEqual(['Fine'])
  })

  it('keeps at most ten entries', () => {
    const entries = Array.from({ length: 12 }, (_, index) => ({ label: `C${index}`, icon: 'chat', url: 'https://ok.example.test' }))

    expect(parseContactChannels(JSON.stringify(entries))).toHaveLength(10)
  })
})

describe('isAllowedChannelUrl', () => {
  it.each([
    ['https://example.test'],
    ['HTTPS://example.test/a?b=c'],
    ['mailto:hi@example.test'],
    ['tel:+15550100200']
  ])('allows %s', (url) => {
    expect(isAllowedChannelUrl(url)).toBe(true)
  })

  it.each([
    ['javascript:alert(1)'],
    ['JaVaScRiPt:alert(1)'],
    ['data:text/html;base64,AAAA'],
    ['http://example.test'],
    ['//example.test'],
    ['/relative'],
    ['example.test'],
    ['https://'],
    ['mailto:'],
    ['tel:'],
    ['https://example.test/a b'],
    ['https://example.test/a\nb'],
    ['']
  ])('refuses %j', (url) => {
    expect(isAllowedChannelUrl(url)).toBe(false)
  })
})
