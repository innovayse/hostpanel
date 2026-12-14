/**
 * Unit tests for the ordering paths: which pages are inside the client area and the client-area twin
 * of each public ordering page.
 *
 * @module tests/composables/useOrderPath.test
 */
import { describe, expect, it } from 'vitest'
import { clientOrderTwin, isClientAreaPath } from '~/composables/useOrderPath'

describe('isClientAreaPath', () => {
  it.each(['/account', '/dashboard', '/ru/order/hosting', '/hy/invoices'])('treats %s as the client area', (path) => {
    expect(isClientAreaPath(path)).toBe(true)
  })

  it.each(['/', '/hosting', '/ru/domains', '/clientele', '/products/client'])('treats %s as the storefront', (path) => {
    expect(isClientAreaPath(path)).toBe(false)
  })
})

describe('clientOrderTwin', () => {
  it.each([
    ['/hosting', '/order/hosting'],
    ['/hosting#plans', '/order/hosting#plans'],
    ['/hosting/pro', '/order/hosting/pro'],
    ['/domains?domain=a.com', '/order/domains?domain=a.com'],
    ['/products', '/order'],
    ['/products/vps-servers', '/order/vps-servers'],
    ['/configure/7?trial=1', '/order/configure/7?trial=1'],
    ['/checkout', '/order/checkout'],
  ])('sends %s to %s', (from, to) => {
    expect(clientOrderTwin(from)).toBe(to)
  })

  it.each(['/', '/about', '/domains/transfer', '/cart', '/products/a/b'])('leaves %s alone', (path) => {
    expect(clientOrderTwin(path)).toBe(path)
  })
})
