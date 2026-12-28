/**
 * Unit tests for ClientInvoicesPayerCard: hidden without an order, the recorded and missing states, the permission and
 * the save, through the real stores and transport against a stub BFF.
 *
 * @module tests/components/client/invoices/PayerCard.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { knownCustomerPinia } from '~/tests/helpers/knownCustomer'
import { mountClient } from '~/tests/helpers/mountClient'
import PayerCard from '~/components/client/invoices/PayerCard.vue'
import { useClientStore } from '~/stores/client'
import { makeClientUser } from '~/tests/helpers/clientUser'
import { invoicePayerPath } from '~/tests/helpers/billingPaths'
import { bodyOf } from '~/tests/helpers/requestBody'
import { readOf, refusal, requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { Permission } from '~/types/permission'
import { waitUntil } from '~/tests/helpers/waitUntil'
import { settle } from '~/tests/helpers/settle'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test. */
let table: StubRouteTable

/** A recorded payer. */
const PAYER = { firstName: 'Bo', lastName: 'K', phone: '+37411223344', email: 'bo@example.test' }

/**
 * Makes the BFF answer the payer read.
 *
 * @param orderId - The order of the invoice.
 * @param payer - The recorded payer.
 */
const answer = (orderId: number | null, payer: typeof PAYER | null): void => {
  table[readOf(invoicePayerPath(5))] = { body: { orderId, orderNumber: orderId ? 'A 1' : null, payer } }
}

/**
 * Mounts the card for a person with the given permissions and waits for the read.
 *
 * @param permissions - The person's flags.
 * @returns The wrapper.
 */
const mountCard = async (permissions: number = Permission.PlaceNewOrders) => {
  const pinia = knownCustomerPinia()
  useClientStore().user = makeClientUser({ permissions, phone: '+37400000000' })
  const wrapper = mountClient(PayerCard, { props: { invoiceId: '5' }, pinia })
  await waitUntil(() => expect(requestsTo(stub.requests, invoicePayerPath(5))).toHaveLength(1))
  await settle(5)
  return wrapper
}

beforeEach(async () => {
  table = {}
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  await stub.close()
})

describe('ClientInvoicesPayerCard', () => {
  it('is hidden for an invoice without an order', async () => {
    answer(null, null)

    expect((await mountCard()).find('[data-testid="invoice-payer"]').exists()).toBe(false)
  })

  it('says none is recorded and prefills the form from the account', async () => {
    answer(1, null)

    const wrapper = await mountCard()

    expect(wrapper.find('[data-testid="invoice-payer-missing"]').exists()).toBe(true)
    expect((wrapper.find('[data-testid="invoice-payer-fields-firstName"]').element as HTMLInputElement).value).toBe('Ada')
  })

  it('edits and saves a recorded payer', async () => {
    answer(1, PAYER)
    table[`PUT ${invoicePayerPath(5)}`] = { status: 204 }
    const wrapper = await mountCard()

    await wrapper.find('[data-testid="invoice-payer-edit"]').trigger('click')
    await wrapper.find('[data-testid="invoice-payer-fields-firstName"]').setValue('Cy')
    await wrapper.find('form').trigger('submit')

    await waitUntil(() => expect(wrapper.find('[data-testid="invoice-payer-details"]').text()).toContain('Cy'))
    expect(bodyOf(requestsTo(stub.requests, invoicePayerPath(5))[1])).toEqual({ payer: { ...PAYER, firstName: 'Cy' } })
  })

  it('forgets a refusal when the edit is cancelled', async () => {
    answer(1, PAYER)
    table[`PUT ${invoicePayerPath(5)}`] = refusal('Refused payer.')
    const wrapper = await mountCard()
    await wrapper.find('[data-testid="invoice-payer-edit"]').trigger('click')
    await wrapper.find('form').trigger('submit')
    await waitUntil(() => expect(wrapper.text()).toContain('Refused payer.'))

    await wrapper.find('[data-testid="invoice-payer-cancel"]').trigger('click')
    await wrapper.find('[data-testid="invoice-payer-edit"]').trigger('click')

    expect(wrapper.text()).not.toContain('Refused payer.')
  })

  it('offers no edit without the permission to place orders', async () => {
    answer(1, PAYER)

    const wrapper = await mountCard(Permission.ViewPayInvoices)

    expect(wrapper.find('[data-testid="invoice-payer-details"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="invoice-payer-edit"]').exists()).toBe(false)
  })

  it('says why the read failed', async () => {
    table[readOf(invoicePayerPath(5))] = refusal('Unavailable.')

    expect((await mountCard()).find('[data-testid="invoice-payer-load-error"]').text()).toContain('Unavailable.')
  })
})
