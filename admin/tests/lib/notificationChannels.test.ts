/**
 * Tests for the notification channel helpers: the tone of each test outcome, the kind arithmetic that keeps the
 * order of the API's list, and the dirty check that ignores the order of the kinds.
 */
import { describe, expect, it } from 'vitest'
import { deliveryTone, isChannelDirty, outcomeTone, withKind } from '@/lib/notificationChannels'
import { NotificationClientAddressKind, NotificationDeliveryStatus, NotificationTestOutcome } from '@/types/notificationChannel'
import type { NotificationChannel, NotificationChannelSettings } from '@/types/notificationChannel'
import { UiTone } from '@/utils/ui/tone'

/** The kinds the API lists, in display order. */
const ALL = ['order.created', 'invoice.paid', 'ticket.opened']

/** A stored channel. */
const stored: NotificationChannel = {
  pluginId: 'chan',
  name: 'Chan',
  available: true,
  locale: 'en',
  eventKinds: ['order.created', 'invoice.paid'],
  clientAddressKind: NotificationClientAddressKind.Email,
  clientEventKinds: ['invoice.paid'],
}

/** The choices of {@link stored}, to build a draft from. */
const same: NotificationChannelSettings = {
  locale: stored.locale,
  eventKinds: stored.eventKinds,
  clientAddressKind: stored.clientAddressKind,
  clientEventKinds: stored.clientEventKinds,
}

describe('outcomeTone', () => {
  it('names a tone for every outcome', () => {
    expect(outcomeTone(NotificationTestOutcome.Delivered)).toBe(UiTone.Success)
    expect(outcomeTone(NotificationTestOutcome.Failed)).toBe(UiTone.Danger)
    expect(outcomeTone(NotificationTestOutcome.Skipped)).toBe(UiTone.Info)
    expect(outcomeTone(NotificationTestOutcome.RetryLater)).toBe(UiTone.Warning)
    expect(outcomeTone(NotificationTestOutcome.Unavailable)).toBe(UiTone.Warning)
  })
})

describe('withKind', () => {
  it('adds a kind in the order of the full list', () => {
    expect(withKind(['ticket.opened'], ALL, 'order.created', true)).toEqual(['order.created', 'ticket.opened'])
  })

  it('removes a kind', () => {
    expect(withKind(ALL, ALL, 'invoice.paid', false)).toEqual(['order.created', 'ticket.opened'])
  })

  it('drops a kind the API no longer lists', () => {
    expect(withKind(['gone.kind', 'invoice.paid'], ALL, 'order.created', true)).toEqual(['order.created', 'invoice.paid'])
  })
})

describe('deliveryTone', () => {
  it('names a tone for every status', () => {
    expect(deliveryTone(NotificationDeliveryStatus.Pending)).toBe(UiTone.Neutral)
    expect(deliveryTone(NotificationDeliveryStatus.Processing)).toBe(UiTone.Info)
    expect(deliveryTone(NotificationDeliveryStatus.Delivered)).toBe(UiTone.Success)
    expect(deliveryTone(NotificationDeliveryStatus.Skipped)).toBe(UiTone.Warning)
    expect(deliveryTone(NotificationDeliveryStatus.Failed)).toBe(UiTone.Danger)
  })
})

describe('isChannelDirty', () => {
  it('is clean for the stored choices, whatever the order of the kinds', () => {
    expect(isChannelDirty({ ...same, eventKinds: ['invoice.paid', 'order.created'] }, stored)).toBe(false)
  })

  it('is dirty when the language changed', () => {
    expect(isChannelDirty({ ...same, locale: 'ru' }, stored)).toBe(true)
  })

  it('is dirty when a kind was added, removed or swapped', () => {
    expect(isChannelDirty({ ...same, eventKinds: [...stored.eventKinds, 'ticket.opened'] }, stored)).toBe(true)
    expect(isChannelDirty({ ...same, eventKinds: ['order.created'] }, stored)).toBe(true)
    expect(isChannelDirty({ ...same, eventKinds: ['order.created', 'ticket.opened'] }, stored)).toBe(true)
  })

  it('is dirty when the client address kind or a client kind changed', () => {
    expect(isChannelDirty({ ...same, clientAddressKind: null }, stored)).toBe(true)
    expect(isChannelDirty({ ...same, clientAddressKind: NotificationClientAddressKind.Phone }, stored)).toBe(true)
    expect(isChannelDirty({ ...same, clientEventKinds: [] }, stored)).toBe(true)
    expect(isChannelDirty({ ...same, clientEventKinds: ['invoice.overdue'] }, stored)).toBe(true)
  })
})
