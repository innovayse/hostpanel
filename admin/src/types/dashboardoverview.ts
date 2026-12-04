import type { ExpiringTrial } from '@/types/expiringtrial'
import type { Invoice } from '@/types/invoice'
import type { ServerOptionDto } from '@/types/server'
import type { TicketListItem } from '@/types/ticket'

/** The lists the dashboard panels read besides the headline statistics; each is empty until loaded. */
export interface DashboardOverview {
  /** The latest invoices, newest first. */
  recentInvoices: Invoice[]
  /** Number of overdue invoices, null until loaded. */
  overdueInvoices: number | null
  /** Number of pending orders waiting for staff, null until loaded. */
  pendingOrders: number | null
  /** Number of domains expiring within 30 days, null until loaded. */
  expiringDomains: number | null
  /** Open tickets of high priority. */
  urgentTickets: TicketListItem[]
  /** The soonest of the trials ending within a week, and how many there are in all. */
  expiringTrials: { items: ExpiringTrial[], total: number }
  /** Servers with their capacity and last test result. */
  servers: ServerOptionDto[]
}
