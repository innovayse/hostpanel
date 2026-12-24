/**
 * Unit tests for the quick search's record entries.
 *
 * @module tests/components/client/layout/palette/recordCommands.test
 */
import { describe, expect, it } from 'vitest'
import { buildRecordCommands } from '~/components/client/layout/palette/recordCommands'
import { Permission } from '~/types/permission'
import type { ClientService } from '~/types/clientservice'
import type { ClientDomain } from '~/types/clientdomain'
import type { ClientInvoice } from '~/types/clientinvoice'
import type { ClientTicket } from '~/types/clientticket'

/** One record of each kind, the input every case starts from. */
const base = {
  services: [{ id: 3, productName: 'Hosting Pro', domain: 'shop.example.com' }] as unknown as ClientService[],
  domains: [{ id: 5, name: 'example.com' }] as unknown as ClientDomain[],
  invoices: [{ id: 42 }] as unknown as ClientInvoice[],
  tickets: [{ id: 7, subject: 'Mail down' }] as unknown as ClientTicket[],
  names: { invoice: 'Invoices' }
}

describe('buildRecordCommands', () => {
  it('lists every section with its page when all is allowed', () => {
    const list = buildRecordCommands({ ...base, mayDo: () => true })

    expect(list.map(entry => entry.to)).toEqual(['/services/3', '/my-domains/5', '/invoices/42', '/tickets/7'])
    expect(list[0]!.label).toContain('shop.example.com')
    expect(list[2]!.label).toContain('#42')
    expect(list[3]!.label).toContain('Mail down')
  })

  it('leaves out sections without permission', () => {
    const list = buildRecordCommands({ ...base, mayDo: flag => flag === Permission.ViewDomains })

    expect(list.map(entry => entry.key)).toEqual(['domain-5'])
  })
})
