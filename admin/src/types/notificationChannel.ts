/**
 * The notification-channel area: plugins that deliver staff notifications, the events each one receives, the language
 * of its messages and the result of a test message. The members of {@link NotificationTestOutcome} are the names the
 * API puts on the wire.
 */

/** How a test message ended. */
export enum NotificationTestOutcome {
  /** The channel accepted the message. */
  Delivered = 'Delivered',
  /** The channel could not take it now; a later try may work. */
  RetryLater = 'RetryLater',
  /** The channel refused the message for good. */
  Failed = 'Failed',
  /** Nothing was sent, because the channel has no use for the message. */
  Skipped = 'Skipped',
  /** The plugin is turned off or not configured. */
  Unavailable = 'Unavailable',
}

/** How a channel reaches a client: the kind of address it messages. */
export enum NotificationClientAddressKind {
  /** The client's phone number. */
  Phone = 'Phone',
  /** The client's e-mail address. */
  Email = 'Email',
}

/** Who a delivery was meant for. */
export enum NotificationAudience {
  /** Staff of the company. */
  Staff = 'Staff',
  /** A client. */
  Client = 'Client',
}

/** Where a delivery stands. */
export enum NotificationDeliveryStatus {
  /** Waiting for its turn. */
  Pending = 'Pending',
  /** Being sent now. */
  Processing = 'Processing',
  /** The channel accepted it. */
  Delivered = 'Delivered',
  /** Nothing was sent, because the channel had no use for it. */
  Skipped = 'Skipped',
  /** The channel refused it or the tries ran out. */
  Failed = 'Failed',
}

/** One plugin that implements a notification channel. */
export interface NotificationChannel {
  /** Id of the plugin. */
  pluginId: string
  /** Display name of the plugin. */
  name: string
  /** False when the plugin is turned off or misconfigured on the Integrations page. */
  available: boolean
  /** Language code of the channel's messages. */
  locale: string
  /** Event kinds the channel receives. */
  eventKinds: string[]
  /** The address kind the channel messages clients at; null when it does not reach clients. */
  clientAddressKind: NotificationClientAddressKind | null
  /** Event kinds the channel sends to clients who opted in. */
  clientEventKinds: string[]
}

/** The notification-channels document: the closed lists to choose from and the channels. */
export interface NotificationChannelsDocument {
  /** Every event kind a channel may receive. */
  kinds: string[]
  /** Every language a channel may write in. */
  locales: string[]
  /** Every event kind a channel may send to clients. */
  clientKinds: string[]
  /** The installed channels. */
  channels: NotificationChannel[]
}

/** What staff choose for one channel; the body of a save. */
export interface NotificationChannelSettings {
  /** Language code of the channel's messages. */
  locale: string
  /** Event kinds the channel receives. */
  eventKinds: string[]
  /** The address kind the channel messages clients at; null for none. */
  clientAddressKind: NotificationClientAddressKind | null
  /** Event kinds the channel sends to clients who opted in. */
  clientEventKinds: string[]
}

/** The answer to a test message. */
export interface NotificationTestResult {
  /** How the test ended. */
  outcome: NotificationTestOutcome
  /** Short machine code that explains the outcome; null when there is none. */
  reason: string | null
}

/** One queued, sent or failed message of the delivery history. */
export interface NotificationDelivery {
  /** Id of the delivery. */
  id: number
  /** Id of the channel's plugin. */
  pluginId: string
  /** Event kind that caused the message. */
  kind: string
  /** Who the message was meant for. */
  audience: NotificationAudience
  /** Id of the client for a client message; null for staff. */
  clientId: number | null
  /** Language code of the message. */
  locale: string
  /** The message text; null when it is not kept (website enquiries). */
  text: string | null
  /** What the message is about (an invoice number, a ticket id); null when there is none. */
  reference: string | null
  /** Where the delivery stands. */
  status: NotificationDeliveryStatus
  /** Number of tries so far. */
  attempts: number
  /** Short machine code of the last failure; null when there was none. */
  lastErrorCode: string | null
  /** When the event happened (ISO 8601). */
  occurredAt: string
  /** When the delivery was queued (ISO 8601). */
  createdAt: string
  /** When the next try is due (ISO 8601). */
  nextAttemptAt: string
  /** When the delivery ended (ISO 8601); null while it is open. */
  completedAt: string | null
  /** True when staff may queue the delivery again. */
  canRetry: boolean
}

/** The narrowing and the page of a delivery history read. */
export interface NotificationDeliveryQuery {
  /** Page number, starting at 1. */
  page: number
  /** Rows per page. */
  pageSize: number
  /** Keep only this channel; every channel when omitted. */
  pluginId?: string
  /** Keep only this status; every status when omitted. */
  status?: NotificationDeliveryStatus
}
