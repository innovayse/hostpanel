/**
 * Unit tests for the ordering paths: which pages are inside the client area and the client-area twin
 * of each public ordering page.
 *
 * @module tests/composables/useOrderPath.test
 */
import { describe, expect, it } from 'vitest'
import { clientOrderTwin, isClientAreaPath } from '~/composables/useOrderPath'

describe('isClientAreaPath', () => {
  it.each(['/client', '/client/dashboard', '/ru/client/order/hosting', '/hy/client'])('treats %s as the client area', (path) => {
    expect(isClientAreaPath(path)).toBe(true)
  })

  it.each(['/', '/hosting', '/ru/domains', '/clientele', '/products/client'])('treats %s as the storefront', (path) => {
    expect(isClientAreaPath(path)).toBe(false)
  })
})

describe('clientOrderTwin', () => {
  it.each([
    ['/hosting', '/client/order/hosting'],
    ['/hosting#plans', '/client/order/hosting#plans'],
    ['/hosting/pro', '/client/order/hosting/pro'],
    ['/domains?domain=a.com', '/client/order/domains?domain=a.com'],
    ['/products', '/client/order'],
    ['/products/vps-servers', '/client/order/vps-servers'],
    ['/configure/7?trial=1', '/client/order/configure/7?trial=1'],
    ['/checkout', '/client/order/checkout'],
  ])('sends %s to %s', (from, to) => {
    expect(clientOrderTwin(from)).toBe(to)
  })

  it.each(['/', '/about', '/domains/transfer', '/cart', '/products/a/b'])('leaves %s alone', (path) => {
    expect(clientOrderTwin(path)).toBe(path)
  })
})
