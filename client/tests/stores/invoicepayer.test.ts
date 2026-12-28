/**
 * Tests for `stores/invoicepayer.ts` through the real billing API composable and transport against a stub server.
 *
 * @module tests/stores/invoicepayer.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { invoicePayerPath } from '../helpers/billingPaths'
import { bodyOf } from '../helpers/requestBody'
import { readOf, refusal, requestsTo, routeTable } from '../helpers/stubRoutes'
import type { StubRouteTable } from '../helpers/stubRoutes'
import type { StubServer } from '../helpers/stubServer'
import { startTransport } from '../helpers/stubTransport'
import { useInvoicePayerStore } from '~/stores/invoicepayer'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test. */
let table: StubRouteTable

/** A payer. */
const PAYER = { firstName: 'Ada', lastName: 'L', phone: '+374', email: 'ada@example.test' }

beforeEach(async () => {
  setActivePinia(createPinia())
  table = { [readOf(invoicePayerPath(5))]: { body: { orderId: 1, orderNumber: 'A 1', payer: null } } }
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  await stub.close()
})

describe('useInvoicePayerStore', () => {
  it('reads the payer of the invoice', async () => {
    const store = useInvoicePayerStore()

    await store.load('5')

    expect(store.info).toEqual({ orderId: 1, orderNumber: 'A 1', payer: null })
  })

  it('keeps the sentence of a failed read', async () => {
    table[readOf(invoicePayerPath(5))] = refusal('No.')
    const store = useInvoicePayerStore()

    await store.load('5')

    expect(store.info).toBeNull()
    expect(store.loadError).toBe('No.')
  })

  it('records the payer and shows it', async () => {
    table[`PUT ${invoicePayerPath(5)}`] = { status: 204 }
    const store = useInvoicePayerStore()
    await store.load('5')

    expect(await store.save('5', PAYER)).toBe(true)

    expect(bodyOf(requestsTo(stub.requests, invoicePayerPath(5))[1])).toEqual({ payer: PAYER })
    expect(store.info?.payer).toEqual(PAYER)
  })

  it('drops the answer of a save once another invoice was read', async () => {
    table[`PUT ${invoicePayerPath(5)}`] = { status: 204 }
    table[readOf(invoicePayerPath(6))] = { body: { orderId: 2, orderNumber: 'A 2', payer: null } }
    const store = useInvoicePayerStore()
    await store.load('5')

    const saved = store.save('5', PAYER)
    const read = store.load('6')

    expect(await saved).toBe(false)
    await read
    expect(store.info).toEqual({ orderId: 2, orderNumber: 'A 2', payer: null })
    expect(store.saving).toBe(false)
  })

  it('keeps the field refusals of a refused save', async () => {
    table[`PUT ${invoicePayerPath(5)}`] = { status: 400, body: { type: 'VALIDATION_ERROR', errors: { 'Payer.Email': ['Bad email.'] } } }
    const store = useInvoicePayerStore()

    expect(await store.save('5', PAYER)).toBe(false)

    expect(store.fieldErrors).toEqual({ 'payer.email': 'Bad email.' })
  })
})
