/**
 * Unit tests for the vendor product field of a licence product: the product choice of a licence reseller group with what it can be
 * bound to, the plain product id field for every other group, a stored product the vendor no longer lists, and the value the
 * field writes back.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import ProductLicenceFields from '@/components/settings/ProductLicenceFields.vue'
import { useServersStore } from '@/stores/servers'
import { json } from '../../helpers/fetch'
import { mountWithApp } from '../../helpers/mount'
import { stubRouteTable } from '../../helpers/routes'
import { serverDto, serverModuleOptionDtos } from '../../helpers/serverFixtures'

/** The vendor's products. */
const products = [
  { id: 'cp-1', name: 'Control panel, one server', bindings: ['IpAddress'] },
  { id: 'cp-2', name: 'Control panel, hostname', bindings: ['Hostname', 'IpAddress'] },
]

/** A refusal with the machine-readable code the catalog branches on. */
const refused = (): Response => json({ type: 'SERVER_NOT_LICENCE', title: 'Refused', status: 409, detail: 'Not a licence plugin.' }, 409)

/**
 * Mounts the field for the given servers with the module options already loaded.
 *
 * @param servers - The servers of the product's group.
 * @param licenceProductId - The stored vendor product id.
 * @returns The mounted field.
 */
const mountFields = async (servers: ReturnType<typeof serverDto>[], licenceProductId = ''): Promise<ReturnType<typeof mountWithApp>> => {
  const wrapper = mountWithApp(ProductLicenceFields, { props: { servers, licenceProductId } })
  // The mount made its Pinia the active one, so the module options the form loads are set on the store the field reads.
  useServersStore().moduleOptions = serverModuleOptionDtos()
  await flushPromises()
  return wrapper
}

describe('ProductLicenceFields', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('offers the vendor products when the group stands on a licence reseller account', async () => {
    stubRouteTable({ 'GET /admin/servers/2/licence/products': () => json(products) })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })])

    expect(wrapper.find('[data-testid="product-form-licence-product"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-licence-product-id"]').exists()).toBe(false)
  })

  it('says what the chosen product can be bound to', async () => {
    stubRouteTable({ 'GET /admin/servers/2/licence/products': () => json(products) })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], 'cp-2')

    expect(wrapper.get('[data-testid="product-form-licence-bindings"]').text()).toBe('Can be bound to: Hostname, IP address')
  })

  it('keeps the plain product id field for a group with no plugin server, without asking any vendor', async () => {
    const mock = stubRouteTable({})
    const wrapper = await mountFields([serverDto({ id: 1, module: 'Linux' })])

    expect(mock).not.toHaveBeenCalled()
    expect(wrapper.find('[data-testid="product-form-licence-product-id"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-licence-product"]').exists()).toBe(false)
  })

  it('keeps the plain product id field when the plugin is no licence plugin', async () => {
    stubRouteTable({ 'GET /admin/servers/2/licence/products': refused })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })])

    expect(wrapper.find('[data-testid="product-form-licence-product-id"]').exists()).toBe(true)
  })

  it('shows a stored product the vendor no longer lists, so saving does not drop it', async () => {
    stubRouteTable({ 'GET /admin/servers/2/licence/products': () => json(products) })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], 'cp-old')

    expect(wrapper.get('[data-testid="product-form-licence-product"]').text()).toContain('cp-old')
  })

  it('writes the typed product id back', async () => {
    const wrapper = await mountFields([])

    await wrapper.get('[data-testid="product-form-licence-product-id"]').setValue('cp-9')

    expect(wrapper.emitted('update:licenceProductId')?.at(-1)).toEqual(['cp-9'])
  })
})
