/**
 * Builds the quick-search entries for the client's own records (services, domains, invoices, tickets).
 *
 * @module components/client/layout/palette/recordCommands
 */
import { FileText, Globe, MessageSquare, Server } from 'lucide-vue-next'
import type { Component } from 'vue'
import { clientDomainPath, clientInvoicePath, clientServicePath, clientTicketPath } from '~/constants/clientRoutes'
import { Permission } from '~/types/permission'
import type { ClientDomain } from '~/types/clientdomain'
import type { ClientInvoice } from '~/types/clientinvoice'
import type { ClientService } from '~/types/clientservice'
import type { ClientTicket } from '~/types/clientticket'

/** A record entry with where it leads. */
export interface RecordCommand {
  /** Stable key. */
  key: string
  /** The text the search matches and the list shows: the identifier first, so a narrow screen keeps it. */
  label: string
  /** Icon of the entry. */
  icon: Component
  /** Group key. */
  group: string
  /** Where it leads, without the language prefix. */
  to: string
}

/** The records the entries are built from, and what the person may see. */
export interface RecordSources {
  /** Services. */
  services: ClientService[]
  /** Domains. */
  domains: ClientDomain[]
  /** Invoices. */
  invoices: ClientInvoice[]
  /** Tickets. */
  tickets: ClientTicket[]
  /** Whether the person holds a permission flag. */
  mayDo: (flag: number) => boolean
  /** Section names used as prefixes of the labels. */
  names: { invoice: string }
}

/** Group keys of the record sections. */
export const RECORD_GROUPS = { services: 'services', domains: 'domains', invoices: 'invoices', tickets: 'tickets' } as const

/**
 * Builds the entries of every section the person may see.
 *
 * @param source - Records, permission check and label texts.
 * @returns The entries, services first.
 */
export const buildRecordCommands = (source: RecordSources): RecordCommand[] => {
  const list: RecordCommand[] = []
  if (source.mayDo(Permission.ViewProductsServices)) {
    for (const service of source.services) {
      const label = [service.domain, service.productName].filter(Boolean).join(' · ')
      list.push({ key: `service-${service.id}`, label, icon: Server, group: RECORD_GROUPS.services, to: clientServicePath(service.id) })
    }
  }
  if (source.mayDo(Permission.ViewDomains)) {
    for (const domain of source.domains) {
      list.push({ key: `domain-${domain.id}`, label: domain.name, icon: Globe, group: RECORD_GROUPS.domains, to: clientDomainPath(domain.id) })
    }
  }
  if (source.mayDo(Permission.ViewPayInvoices)) {
    for (const invoice of source.invoices) {
      list.push({ key: `invoice-${invoice.id}`, label: `${source.names.invoice} #${invoice.id}`, icon: FileText, group: RECORD_GROUPS.invoices, to: clientInvoicePath(invoice.id) })
    }
  }
  if (source.mayDo(Permission.ViewOpenSupportTickets)) {
    for (const ticket of source.tickets) {
      list.push({ key: `ticket-${ticket.id}`, label: `#${ticket.id} ${ticket.subject}`, icon: MessageSquare, group: RECORD_GROUPS.tickets, to: clientTicketPath(ticket.id) })
    }
  }
  return list
}
