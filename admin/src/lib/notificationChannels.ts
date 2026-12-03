/**
 * Helpers of the notification-channels screen: the tone of a test outcome and of a delivery status, the set arithmetic
 * on a channel's event kinds and the check whether a channel's draft differs from what is stored.
 */
import { NotificationDeliveryStatus, NotificationTestOutcome } from '@/types/notificationChannel'
import type { NotificationChannel, NotificationChannelSettings } from '@/types/notificationChannel'
import { UiTone } from '@/utils/ui/tone'

/** The tone each test outcome is shown in. */
const OUTCOME_TONES: Record<NotificationTestOutcome, UiTone> = {
  [NotificationTestOutcome.Delivered]: UiTone.Success,
  [NotificationTestOutcome.RetryLater]: UiTone.Warning,
  [NotificationTestOutcome.Failed]: UiTone.Danger,
  [NotificationTestOutcome.Skipped]: UiTone.Info,
  [NotificationTestOutcome.Unavailable]: UiTone.Warning,
}

/** The tone each delivery status is shown in. */
const DELIVERY_TONES: Record<NotificationDeliveryStatus, UiTone> = {
  [NotificationDeliveryStatus.Pending]: UiTone.Neutral,
  [NotificationDeliveryStatus.Processing]: UiTone.Info,
  [NotificationDeliveryStatus.Delivered]: UiTone.Success,
  [NotificationDeliveryStatus.Skipped]: UiTone.Warning,
  [NotificationDeliveryStatus.Failed]: UiTone.Danger,
}

/**
 * The tone a delivery status is shown in.
 *
 * @param status - Where the delivery stands.
 * @returns Success for a delivery, danger for a failure, warning for a skip, info while it is sent, neutral while it waits.
 */
export const deliveryTone = (status: NotificationDeliveryStatus): UiTone => DELIVERY_TONES[status]

/**
 * Whether two lists hold the same kinds, the order aside.
 *
 * @param a - One list.
 * @param b - The other list.
 * @returns True when both hold the same kinds.
 */
const sameKinds = (a: readonly string[], b: readonly string[]): boolean =>
  a.length === b.length && a.every((kind) => b.includes(kind))

/**
 * The tone a test outcome is shown in.
 *
 * @param outcome - How the test ended.
 * @returns Success for a delivery, warning for one that may work later or a channel that is off, danger for a failure, info for a skip.
 */
export const outcomeTone = (outcome: NotificationTestOutcome): UiTone => OUTCOME_TONES[outcome]

/**
 * Adds or removes one event kind, keeping the order of the full list of kinds.
 *
 * @param selected - The kinds chosen now.
 * @param all - Every kind there is, in display order.
 * @param kind - The kind being switched.
 * @param on - Whether the kind should be chosen.
 * @returns A new list; kinds the API does not list any more are dropped.
 */
export const withKind = (selected: readonly string[], all: readonly string[], kind: string, on: boolean): string[] =>
  all.filter((candidate) => (candidate === kind ? on : selected.includes(candidate)))

/**
 * Whether the draft of a channel differs from the stored choices, the order of the kinds aside.
 *
 * @param draft - The choices being edited.
 * @param stored - The channel as the API holds it.
 * @returns True when the language, the client address kind or either set of kinds differs.
 */
export const isChannelDirty = (draft: NotificationChannelSettings, stored: NotificationChannel): boolean =>
  draft.locale !== stored.locale
  || draft.clientAddressKind !== stored.clientAddressKind
  || !sameKinds(draft.eventKinds, stored.eventKinds)
  || !sameKinds(draft.clientEventKinds, stored.clientEventKinds)
