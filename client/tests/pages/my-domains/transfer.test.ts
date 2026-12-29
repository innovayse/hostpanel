/**
 * Tests for `pages/my-domains/transfer.vue` against the real domains store, the real billing and
 * domains API composables and the real transport, with a stub BFF answering on a real socket
 * (nothing of ours is mocked): the prefilled form, the order and the outcomes.
 *
 * @module tests/pages/my-domains/transfer.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { stubClientRuntime } from '~/tests/helpers/mountClient'
import { mountRenderedClientPage } from '~/tests/helpers/renderedPage'
import { bodyOf } from '~/tests/helpers/requestBody'
import { BillingEndpoint } from '~/tests/helpers/billingPaths'
import { CatalogPath } from '~/tests/helpers/catalogPaths'
import { DomainEndpoint } from '~/tests/helpers/domainPanelPaths'
import { clientInvoicePath } from '~/constants/clientRoutes'
import { readOf, requestsTo, routeTable, writeOf } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import TransferPage from '~/pages/my-domains/transfer.vue'
import { settle } from '~/tests/helpers/settle'
import { AccountEndpoint } from '~/tests/helpers/accountPaths'
import { makeClientUser } from '~/tests/helpers/clientUser'
import { waitUntil } from '~/tests/helpers/waitUntil'

/** The `data-testid` of an element the page always renders once its payment methods are read. */
const PAGE_MARKER = 'transfer-back'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test; a test changes them before it mounts. */
let table: StubRouteTable

/** A gateway. */
const card = { module: 'card_gateway', displayName: 'Card gateway', supportsStoredCredentials: false }

beforeEach(async () => {
  stubClientRuntime({ query: { domain: 'moving.org', eppcode: 'AUTH-1' } })
  table = { [readOf(BillingEndpoint.OrderPaymentMethods)]: { body: [card] } }
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  await stub.close()
})

/**
 * Mounts the page and waits until it has read the profile the payer starts from; nothing can be ordered before.
 *
 * @returns The wrapper.
 */
const mountTransfer = async () => {
  const wrapper = await mountRenderedClientPage(TransferPage, PAGE_MARKER)
  await waitUntil(() => expect(requestsTo(stub.requests, AccountEndpoint.Me)).toHaveLength(1))
  await settle(5)
  return wrapper
}

describe('domain transfer page', () => {
  it('prefills the domain and the code from the query', async () => {
    const wrapper = await mountTransfer()

    expect((wrapper.find('[data-testid="transfer-domain"]').element as HTMLInputElement).value).toBe('moving.org')
    expect((wrapper.find('[data-testid="transfer-epp"]').element as HTMLInputElement).value).toBe('AUTH-1')
  })

  it('has a placeholder on every field', async () => {
    const wrapper = await mountTransfer()

    expect(wrapper.find('[data-testid="transfer-domain"]').attributes('placeholder')).toBe('client.domainTransfer.domainPlaceholder')
    expect(wrapper.find('[data-testid="transfer-epp"]').attributes('placeholder')).toBe('client.domainTransfer.eppPlaceholder')
  })

  it('asks for the payer\'s fields when the profile cannot be read', async () => {
    const wrapper = await mountTransfer()

    expect(wrapper.find('[data-testid="transfer-payer-fields"]').exists()).toBe(true)
  })

  it('preselects the first saved payment method and enables the order', async () => {
    const wrapper = await mountTransfer()

    expect(wrapper.find('[data-testid="transfer-submit"]').attributes('disabled')).toBeUndefined()
  })

  it('says so, and cannot order, when there is no payment method', async () => {
    table[readOf(BillingEndpoint.OrderPaymentMethods)] = { body: [] }

    const wrapper = await mountTransfer()

    expect(wrapper.find('[data-testid="transfer-no-payment"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="transfer-submit"]').attributes('disabled')).toBeDefined()
  })

  it('places the order and links to the invoice', async () => {
    table[writeOf(DomainEndpoint.TransferOrder)] = { body: { orderId: 3, invoiceId: 90 } }
    const wrapper = await mountTransfer()

    await wrapper.find('form').trigger('submit')

    await waitUntil(() => expect(wrapper.find('[data-testid="transfer-success"]').exists()).toBe(true))
    expect(bodyOf(requestsTo(stub.requests, DomainEndpoint.TransferOrder)[0])).toMatchObject({ domain: 'moving.org', eppcode: 'AUTH-1', years: 1, paymentmethod: 'card_gateway' })
    expect(wrapper.find('[data-testid="transfer-pay-invoice"]').attributes('href')).toBe(clientInvoicePath(90))
  })

  it('sends the account as the payer with the order', async () => {
    table[readOf(AccountEndpoint.Me)] = { body: makeClientUser({ phone: '+37411223344' }) }
    table[writeOf(DomainEndpoint.TransferOrder)] = { body: { orderId: 3, invoiceId: 90 } }
    const wrapper = await mountTransfer()

    await wrapper.find('form').trigger('submit')

    await waitUntil(() => expect(requestsTo(stub.requests, DomainEndpoint.TransferOrder)).toHaveLength(1))
    expect(bodyOf(requestsTo(stub.requests, DomainEndpoint.TransferOrder)[0])).toMatchObject({
      payer: { firstName: 'Ada', lastName: 'Lovelace', phone: '+37411223344', email: 'ada@example.test' },
      domainContacts: { technical: { firstName: 'Ada', shareWithRegistry: false } },
    })
  })

  it('asks for the extra fields of the typed domain and sends the values with the order', async () => {
    table[readOf(CatalogPath.DomainFields)] = {
      body: [{
        key: 'holder-number', label: 'Holder number', type: 'Text', required: true, description: null, placeholder: null,
        pattern: null, minLength: null, maxLength: null, options: [],
      }],
    }
    table[writeOf(DomainEndpoint.TransferOrder)] = { body: { orderId: 3, invoiceId: 90 } }
    const wrapper = await mountTransfer()

    await waitUntil(() => expect(wrapper.find('[data-testid="transfer-fields-holder-number"]').exists()).toBe(true))
    expect(requestsTo(stub.requests, CatalogPath.DomainFields)[0]?.url)
      .toBe(CatalogPath.DomainFields + '?domain=moving.org&operation=transfer&holder=individual')
    await wrapper.find('[data-testid="transfer-fields-holder-number"]').setValue('N-3')
    await wrapper.find('form').trigger('submit')

    await waitUntil(() => expect(requestsTo(stub.requests, DomainEndpoint.TransferOrder)).toHaveLength(1))
    expect(bodyOf(requestsTo(stub.requests, DomainEndpoint.TransferOrder)[0])).toMatchObject({ extendedAttributes: { 'holder-number': 'N-3' } })
  })

  it('shows the refusal and keeps the form when the order fails', async () => {
    table[writeOf(DomainEndpoint.TransferOrder)] = { status: 409, body: { detail: 'Domain is locked.' } }
    const wrapper = await mountTransfer()

    await wrapper.find('form').trigger('submit')

    await waitUntil(() => expect(wrapper.find('[data-testid="ui-form-error"]').text()).toContain('Domain is locked.'))
    expect(wrapper.find('[data-testid="transfer-success"]').exists()).toBe(false)
  })
})
