/**
 * Fixtures for the failed accounting deliveries screen.
 */
import type { FailedAccountingEvent } from '../../src/types/accountingevent'
import { AccountingEventErrorCode, AccountingEventKind } from '../../src/types/accountingevent'
import type { PaginatedList } from '../../src/types/paginatedlist'

/** Two failed deliveries: an invoice event and the event of a credit note whose document is gone. */
export const failedEvents: FailedAccountingEvent[] = [
  {
    id: 11,
    pluginId: 'ledger-sync',
    kind: AccountingEventKind.InvoicePaid,
    invoiceId: 5,
    creditNoteId: null,
    transactionId: 3,
    documentDeleted: false,
    attempts: 4,
    lastErrorCode: AccountingEventErrorCode.PluginTimedOut,
    createdAt: '2026-10-14T10:00:00Z',
  },
  {
    id: 12,
    pluginId: 'ledger-sync',
    kind: AccountingEventKind.CreditNoteIssued,
    invoiceId: null,
    creditNoteId: 7,
    transactionId: null,
    documentDeleted: true,
    attempts: 2,
    lastErrorCode: AccountingEventErrorCode.DocumentUnavailable,
    createdAt: '2026-10-13T09:00:00Z',
  },
]

/**
 * `GET /api/billing/accounting-events/failed` for the given events.
 *
 * @param items - The events the page holds.
 * @returns The page body.
 */
export const failedEventsPage = (items: FailedAccountingEvent[]): PaginatedList<FailedAccountingEvent> => ({
  items,
  pageNumber: 1,
  pageSize: 25,
  totalCount: items.length,
  totalPages: 1,
})
