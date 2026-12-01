/**
 * Unit tests for the package, image and rebuild image fields of a product: the plan, image and rebuild choices of a virtual server
 * platform, the plain package text field for every other group, a stored plan or image the platform no longer lists, and the
 * values the fields write back.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import ProductVirtualServerFields from '@/components/settings/ProductVirtualServerFields.vue'
import { useServersStore } from '@/stores/servers'
import { json } from '../../helpers/fetch'
import { mountWithApp } from '../../helpers/mount'
import { stubRouteTable } from '../../helpers/routes'
import { serverDto, serverModuleOptionDtos } from '../../helpers/serverFixtures'

/** The platform's plans. */
const plans = [
  { name: 'Small', cpuCores: 2, memoryBytes: 4 * 1024 ** 3, diskBytes: null },
  { name: 'Large', cpuCores: null, memoryBytes: null, diskBytes: null },
]

/** The platform's images. */
const images = [{ id: 'img-ubuntu', name: 'Ubuntu 24.04' }, { id: 'img-debian', name: 'Debian 12' }]

/** A refusal with the machine-readable code the catalog branches on. */
const refused = (): Response => json({ type: 'SERVER_NOT_VIRTUAL_SERVER', title: 'Refused', status: 409, detail: 'Not a platform.' }, 409)

/**
 * Mounts the fields for the given servers with the module options already loaded.
 *
 * @param servers - The servers of the product's group.
 * @param models - The values the fields start with.
 * @returns The mounted fields.
 */
const mountFields = async (
  servers: ReturnType<typeof serverDto>[],
  models: { packageName?: string; imageId?: string; rebuildImageIds?: string[] } = {},
): Promise<ReturnType<typeof mountWithApp>> => {
  const wrapper = mountWithApp(ProductVirtualServerFields, {
    props: { servers, packageName: models.packageName ?? '', imageId: models.imageId ?? '', rebuildImageIds: models.rebuildImageIds ?? [] },
  })
  // The mount made its Pinia the active one, so the module options the form loads are set on the store the fields read.
  useServersStore().moduleOptions = serverModuleOptionDtos()
  await flushPromises()
  return wrapper
}

describe('ProductVirtualServerFields', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('offers the plans, the images and a tick per image when the group stands on a virtual server platform', async () => {
    const mock = stubRouteTable({
      'GET /admin/servers/2/virtual-server/plans': () => json(plans),
      'GET /admin/servers/2/virtual-server/images': () => json(images),
    })
    const wrapper = await mountFields([serverDto({ id: 1, module: 'CPanel' }), serverDto({ id: 2, module: 'hestiacp' })])

    expect(mock).toHaveBeenCalledTimes(2)
    expect(wrapper.find('[data-testid="product-form-package"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="product-form-plan"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-image"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-rebuild-image-img-ubuntu"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-rebuild-image-img-debian"]').exists()).toBe(true)
  })

  it('keeps the plain package field for a group with no plugin server, without asking any platform', async () => {
    const mock = stubRouteTable({})
    const wrapper = await mountFields([serverDto({ id: 1, module: 'CPanel' })])

    expect(mock).not.toHaveBeenCalled()
    expect(wrapper.find('[data-testid="product-form-package"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-plan"]').exists()).toBe(false)
  })

  it('keeps the plain package field when the plugin is no virtual server platform', async () => {
    stubRouteTable({ 'GET /admin/servers/2/virtual-server/plans': refused })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })])

    expect(wrapper.find('[data-testid="product-form-package"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-plan"]').exists()).toBe(false)
  })

  it('shows a stored plan and image the platform no longer lists, so saving does not drop them', async () => {
    stubRouteTable({
      'GET /admin/servers/2/virtual-server/plans': () => json(plans),
      'GET /admin/servers/2/virtual-server/images': () => json(images),
    })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], {
      packageName: 'Retired', imageId: 'img-old', rebuildImageIds: ['img-old'],
    })

    expect(wrapper.get('[data-testid="product-form-plan"]').text()).toContain('Retired')
    expect(wrapper.get('[data-testid="product-form-image"]').text()).toContain('img-old')
    expect(wrapper.get('[data-testid="product-form-rebuild-image-img-old"]').attributes('aria-checked')).toBe('true')
  })

  it('writes the ticked rebuild images back, and an unticked one away', async () => {
    stubRouteTable({
      'GET /admin/servers/2/virtual-server/plans': () => json(plans),
      'GET /admin/servers/2/virtual-server/images': () => json(images),
    })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], { rebuildImageIds: ['img-debian'] })

    await wrapper.get('[data-testid="product-form-rebuild-image-img-ubuntu"]').trigger('click')
    expect(wrapper.emitted('update:rebuildImageIds')?.at(-1)).toEqual([['img-debian', 'img-ubuntu']])

    await wrapper.get('[data-testid="product-form-rebuild-image-img-debian"]').trigger('click')
    expect(wrapper.emitted('update:rebuildImageIds')?.at(-1)).toEqual([['img-ubuntu']])
  })
})
