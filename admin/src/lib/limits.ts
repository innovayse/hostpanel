/**
 * Timings and sizes shared by several screens: how long a notice stays up, how long a search waits
 * for the last keystroke, how many rows a page holds, how long a text field may be. A screen imports
 * the name instead of repeating the number, so one value changes in one place.
 */

import { PollKind } from '@/types/poller'

/** Milliseconds in a second. */
export const MS_PER_SECOND = 1000

/** Milliseconds in a minute. */
export const MS_PER_MINUTE = 60 * MS_PER_SECOND

/** Milliseconds in a day. */
export const MS_PER_DAY = 24 * 60 * MS_PER_MINUTE

/** Bytes in a kilobyte, to show a file size in KB. */
export const BYTES_PER_KB = 1024

/** How long a "saved" or "done" notice stays on screen, in milliseconds. */
export const NOTICE_VISIBLE_MS = 3 * MS_PER_SECOND

/** How long typing must pause before a search is sent, in milliseconds. */
export const SEARCH_DEBOUNCE_MS = 300

/** Rows per page of an ordinary list. */
export const DEFAULT_PAGE_SIZE = 20

/** Page sizes a list's rows-per-page select offers. */
export const PAGE_SIZE_OPTIONS = [10, 20, 50, 100]

/** Rows per page of a ledger-style list (invoices, transactions, activity). */
export const LEDGER_PAGE_SIZE = 25

/** Rows per page of a report table. */
export const REPORT_PAGE_SIZE = 50

/** Rows fetched at once to fill a picker or a whole-client list. */
export const LOOKUP_PAGE_SIZE = 100

/** Longest a one-line text setting (a name, a tagline, a contact line) may be. */
export const SHORT_TEXT_MAX_LENGTH = 200

/** Longest an analytics script address may be; the API refuses longer ones. */
export const ANALYTICS_SCRIPT_URL_MAX_LENGTH = 2048

/** Longest a chat server token or address may be. */
export const CHAT_SETTING_MAX_LENGTH = 300

/** Longest legal text of one page and language the storefront settings take; the API's `ProtectedValueLimits.LegalTextValue`. */
export const LEGAL_TEXT_MAX_LENGTH = 12000

/** Longest description the API accepts for a billable item (its create validator's limit). */
export const BILLABLE_ITEM_DESCRIPTION_MAX_LENGTH = 500

/** Length of an ISO 4217 currency code, alpha or numeric. */
export const CURRENCY_CODE_LENGTH = 3

/** Most decimal places a currency may show. */
export const CURRENCY_MAX_DECIMALS = 4

/** Smallest step of an exchange rate to the base currency. */
export const EXCHANGE_RATE_STEP = 0.00000001

/** Length of a one-time sign-in code. */
export const TWO_FACTOR_CODE_LENGTH = 6

/** The top of a percentage. */
export const MAX_PERCENT = 100

/** How long a "copied" confirmation stays on screen, in milliseconds. */
export const COPIED_VISIBLE_MS = 2 * MS_PER_SECOND

/** Longest name a tax rule may have (the create and update validators' limit). */
export const TAX_RULE_NAME_MAX_LENGTH = 100

/** Longest region a tax rule may be limited to. */
export const TAX_RULE_REGION_MAX_LENGTH = 100

/** Smallest step of a tax rate, in percent: the rate is kept to three decimals. */
export const TAX_RATE_STEP = 0.001

/** Longest tax identification number a client may have. */
export const CLIENT_TAX_ID_MAX_LENGTH = 50

/** Longest reason a client's tax exemption may be given. */
export const CLIENT_TAX_EXEMPTION_REASON_MAX_LENGTH = 500

/** How often each kind of poller reads, in milliseconds: the one table `usePoller` takes its interval from. */
export const POLL_INTERVALS_MS: Record<PollKind, number> = {
  [PollKind.MigrationStatus]: 2 * MS_PER_SECOND,
  [PollKind.ServerRestart]: 2 * MS_PER_SECOND,
  [PollKind.PluginFollowUp]: 3 * MS_PER_SECOND,
  [PollKind.ProcessingClock]: MS_PER_SECOND,
  [PollKind.DemoCountdown]: MS_PER_MINUTE,
}

/** How long the panel waits for the server to come back after a restart before it offers a retry, in milliseconds. */
export const RESTART_TIMEOUT_MS = 2 * MS_PER_MINUTE
