/**
 * Unit tests for the certificate server and authority product fields of a certificate product: the operator picks the CA server
 * from the group's plugin servers (nothing is picked automatically), the product choice of the chosen account with what the chosen
 * product is, the plain product id field otherwise, a stored server or product that is no longer offered, and the values the
 * fields write back.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import ProductCertificateFields from '@/components/settings/ProductCertificateFields.vue'
import { useServersStore } from '@/stores/servers'
import { json } from '../../helpers/fetch'
import { mountWithApp } from '../../helpers/mount'
import { stubRouteTable } from '../../helpers/routes'
import { pickOption } from '../../helpers/select'
import { serverDto, serverModuleOptionDtos } from '../../helpers/serverFixtures'

/** The authority's products. */
const products = [
  { id: 'dv-1', name: 'Domain certificate', validationLevel: 'Domain', coverage: 'Single', maxSans: 1, termsMonths: [12, 24], cost: 9.5, currency: 'USD' },
  { id: 'wc-1', name: 'Wildcard certificate', validationLevel: 'Organization', coverage: 'Wildcard', maxSans: 100, termsMonths: [12], cost: null, currency: null },
]

/** A refusal with the machine-readable code the catalog branches on. */
const refused = (): Response => json({ type: 'SERVER_NOT_CERTIFICATE', title: 'Refused', status: 409, detail: 'Not a certificate plugin.' }, 409)

/**
 * Mounts the field for the given servers with the module options already loaded.
 *
 * @param servers - The servers of the product's group.
 * @param packageName - The stored authority product id.
 * @param certificateServerId - The stored certificate server; null for none.
 * @returns The mounted field.
 */
const mountFields = async (
  servers: ReturnType<typeof serverDto>[],
  packageName = '',
  certificateServerId: number | null = null,
): Promise<ReturnType<typeof mountWithApp>> => {
  const wrapper = mountWithApp(ProductCertificateFields, { props: { servers, packageName, certificateServerId } })
  // The mount made its Pinia the active one, so the module options the form loads are set on the store the field reads.
  useServersStore().moduleOptions = serverModuleOptionDtos()
  await flushPromises()
  return wrapper
}

describe('ProductCertificateFields', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('offers the authority products when the group stands on a certificate authority account', async () => {
    stubRouteTable({ 'GET /admin/servers/2/certificate/products': () => json(products) })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], '', 2)

    expect(wrapper.find('[data-testid="product-form-certificate-product"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-certificate-product-id"]').exists()).toBe(false)
  })

  it('says what the chosen product is: level, coverage, names, terms and cost', async () => {
    stubRouteTable({ 'GET /admin/servers/2/certificate/products': () => json(products) })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], 'dv-1', 2)

    const facts = wrapper.get('[data-testid="product-form-certificate-facts"]').text()
    expect(facts).toContain('Domain validation')
    expect(facts).toContain('Single name')
    expect(facts).toContain('Up to 1 names')
    expect(facts).toContain('12, 24')
    expect(facts).toContain('9.50 USD')
  })

  it('leaves the cost out when the authority does not give one', async () => {
    stubRouteTable({ 'GET /admin/servers/2/certificate/products': () => json(products) })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], 'wc-1', 2)

    expect(wrapper.get('[data-testid="product-form-certificate-facts"]').text()).not.toContain('Cost')
  })

  it('keeps the plain product id field for a group with no plugin server, without asking any authority', async () => {
    const mock = stubRouteTable({})
    const wrapper = await mountFields([serverDto({ id: 1, module: 'Linux' })])

    expect(mock).not.toHaveBeenCalled()
    expect(wrapper.find('[data-testid="product-form-certificate-product-id"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-certificate-product"]').exists()).toBe(false)
  })

  it('keeps the plain product id field when the plugin is no certificate plugin', async () => {
    stubRouteTable({ 'GET /admin/servers/2/certificate/products': refused })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], '', 2)

    expect(wrapper.find('[data-testid="product-form-certificate-product-id"]').exists()).toBe(true)
  })

  it('shows a stored product the authority no longer lists, so saving does not drop it', async () => {
    stubRouteTable({ 'GET /admin/servers/2/certificate/products': () => json(products) })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], 'old-1', 2)

    expect(wrapper.get('[data-testid="product-form-certificate-product"]').text()).toContain('old-1')
  })

  it('writes the typed product id back', async () => {
    const wrapper = await mountFields([])

    await wrapper.get('[data-testid="product-form-certificate-product-id"]').setValue('dv-9')

    expect(wrapper.emitted('update:packageName')?.at(-1)).toEqual(['dv-9'])
  })

  it('offers the group plugin servers to pick from and asks no authority before one is picked', async () => {
    const mock = stubRouteTable({ 'GET /admin/servers/2/certificate/products': () => json(products) })
    const wrapper = await mountFields([serverDto({ id: 1, module: 'Linux' }), serverDto({ id: 2, name: 'ca-one', module: 'hestiacp' })])

    const picker = wrapper.find('[data-testid="product-form-certificate-server"]')
    expect(picker.exists()).toBe(true)
    expect(mock).not.toHaveBeenCalled()
    expect(wrapper.find('[data-testid="product-form-certificate-product-id"]').exists()).toBe(true)
  })

  it('writes the picked certificate server back', async () => {
    stubRouteTable({ 'GET /admin/servers/2/certificate/products': () => json(products) })
    const wrapper = await mountFields([serverDto({ id: 2, name: 'ca-one', module: 'hestiacp' })])

    await pickOption(wrapper, 'product-form-certificate-server', 'ca-one')

    expect(wrapper.emitted('update:certificateServerId')?.at(-1)).toEqual([2])
  })

  it('keeps a stored certificate server that is no longer in the group as an option', async () => {
    stubRouteTable({ 'GET /admin/servers/9/certificate/products': refused })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], '', 9)

    expect(wrapper.get('[data-testid="product-form-certificate-server"]').text()).toContain('#9')
  })
})
