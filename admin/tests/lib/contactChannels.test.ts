/**
 * Tests for the contact channel list helpers: reading the stored text, the checks that mirror the API, and
 * writing the text back.
 */
import { describe, expect, it } from 'vitest'
import {
  ContactChannelIcon,
  ContactChannelProblem,
  contactChannelProblems,
  isAllowedContactChannelUrl,
  parseContactChannels,
  serializeContactChannels,
} from '@/lib/contactChannels'
import type { ContactChannelEntry } from '@/lib/contactChannels'

/**
 * Builds an entry, valid unless a field is replaced.
 *
 * @param patch - The fields to replace.
 * @returns The entry.
 */
const entry = (patch: Partial<ContactChannelEntry> = {}): ContactChannelEntry => ({
  label: 'Chat with us',
  icon: ContactChannelIcon.Chat,
  url: 'https://chat.example.com/acme',
  hint: '',
  ...patch,
})

describe('isAllowedContactChannelUrl', () => {
  it.each([
    ['https://example.com'],
    ['HTTPS://example.com/a?b=c#d'],
    ['mailto:hi@example.com'],
    ['mailto:hi@example.com?subject=Hello'],
    ['tel:+15550100200'],
    ['tel:555-010-0200'],
  ])('allows %s', (url) => {
    expect(isAllowedContactChannelUrl(url)).toBe(true)
  })

  it.each([
    ['javascript:alert(1)'],
    ['JaVaScRiPt:alert(1)'],
    ['data:text/html;base64,AAAA'],
    ['http://example.com'],
    ['//example.com'],
    ['example.com'],
    ['https://'],
    ['https:///x'],
    ['https://good.example@evil.example/'],
    ['https://evil.example\\@good.example/'],
    ['https://example.com/a b'],
    ['mailto:'],
    ['mailto:no-at-sign'],
    ['tel:'],
    ['tel:abc'],
    ['tel:+1 555'],
    [''],
  ])('refuses %j', (url) => {
    expect(isAllowedContactChannelUrl(url)).toBe(false)
  })
})

describe('contactChannelProblems', () => {
  it('finds nothing wrong with a valid entry, with or without a hint', () => {
    expect(contactChannelProblems(entry())).toEqual([])
    expect(contactChannelProblems(entry({ hint: 'We reply within an hour' }))).toEqual([])
  })

  it('flags a blank or too long label', () => {
    expect(contactChannelProblems(entry({ label: '   ' }))).toEqual([ContactChannelProblem.Label])
    expect(contactChannelProblems(entry({ label: 'x'.repeat(60) }))).toEqual([])
    expect(contactChannelProblems(entry({ label: 'x'.repeat(61) }))).toEqual([ContactChannelProblem.Label])
  })

  it('flags an address with a disallowed scheme and one that is too long', () => {
    expect(contactChannelProblems(entry({ url: 'javascript:alert(1)' }))).toEqual([ContactChannelProblem.Url])
    expect(contactChannelProblems(entry({ url: '' }))).toEqual([ContactChannelProblem.Url])
    expect(contactChannelProblems(entry({ url: `https://example.com/${'p'.repeat(481)}` }))).toEqual([ContactChannelProblem.UrlTooLong])
    expect(contactChannelProblems(entry({ url: `https://example.com/${'p'.repeat(480)}` }))).toEqual([])
  })

  it('flags a hint past 200 characters', () => {
    expect(contactChannelProblems(entry({ hint: 'h'.repeat(200) }))).toEqual([])
    expect(contactChannelProblems(entry({ hint: 'h'.repeat(201) }))).toEqual([ContactChannelProblem.Hint])
  })

  it('ignores the spaces the API trims', () => {
    expect(contactChannelProblems(entry({ label: '  Chat  ', url: ' https://example.com ' }))).toEqual([])
  })
})

describe('parseContactChannels', () => {
  it('reads the stored list in order', () => {
    expect(parseContactChannels('[{"label":"A","icon":"phone","url":"tel:+15550100200","hint":"h"},{"label":"B","icon":"mail","url":"mailto:a@b.co"}]')).toEqual([
      { label: 'A', icon: 'phone', url: 'tel:+15550100200', hint: 'h' },
      { label: 'B', icon: 'mail', url: 'mailto:a@b.co', hint: '' },
    ])
  })

  it.each([[''], ['  '], ['not json'], ['{}'], ['"x"']])('reads %j as no entries', (raw) => {
    expect(parseContactChannels(raw)).toEqual([])
  })

  it('keeps a half-filled entry for the operator to finish, with the default icon for an unknown one', () => {
    expect(parseContactChannels('[{"label":"A","icon":"brand-logo"},null,3]')).toEqual([
      { label: 'A', icon: 'chat', url: '', hint: '' },
    ])
  })
})

describe('serializeContactChannels', () => {
  it('writes an empty list as the empty string, which the API takes as unset', () => {
    expect(serializeContactChannels([])).toBe('')
  })

  it('writes compact JSON in the API order and leaves an empty hint out', () => {
    expect(serializeContactChannels([entry(), entry({ label: 'Call', icon: ContactChannelIcon.Phone, url: 'tel:+15550100200', hint: 'Weekdays' })])).toBe(
      '[{"label":"Chat with us","icon":"chat","url":"https://chat.example.com/acme"},{"label":"Call","icon":"phone","url":"tel:+15550100200","hint":"Weekdays"}]',
    )
  })

  it('round-trips through parse', () => {
    const entries = [entry({ hint: 'x' }), entry({ label: 'Mail', icon: ContactChannelIcon.Mail, url: 'mailto:a@b.co' })]

    expect(parseContactChannels(serializeContactChannels(entries))).toEqual(entries)
  })
})
