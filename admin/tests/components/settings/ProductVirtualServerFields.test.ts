/**
 * Unit tests for the package, image, rebuild image and location fields of a product: the plan, image, rebuild and location choices
 * of a virtual server platform, plans narrowed to the ticked locations, the plain package text field for every other group, a stored plan or image the platform no longer lists, and the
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
  { name: 'Small', displayName: null, cpuCores: 2, memoryBytes: 4 * 1024 ** 3, diskBytes: null },
  { name: 'Large', displayName: null, cpuCores: null, memoryBytes: null, diskBytes: null },
]

/** The platform's images. */
const images = [{ id: 'img-ubuntu', name: 'Ubuntu 24.04' }, { id: 'img-debian', name: 'Debian 12' }]

/** The platform's locations: Frankfurt offers only the small plan, Amsterdam says nothing about plans (every plan). */
const locations = [
  { id: 'loc-fra', name: 'Frankfurt', countryCode: 'DE', city: null, availablePlans: ['Small'] },
  { id: 'loc-ams', name: 'Amsterdam', countryCode: 'NL', city: null, availablePlans: null },
]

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
  models: { packageName?: string; imageId?: string; rebuildImageIds?: string[]; locationIds?: string[]; allowClientForcePowerOff?: boolean } = {},
): Promise<ReturnType<typeof mountWithApp>> => {
  const wrapper = mountWithApp(ProductVirtualServerFields, {
    props: {
      servers,
      packageName: models.packageName ?? '',
      imageId: models.imageId ?? '',
      rebuildImageIds: models.rebuildImageIds ?? [],
      locationIds: models.locationIds ?? [],
      allowClientForcePowerOff: models.allowClientForcePowerOff ?? false,
    },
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
    const wrapper = await mountFields([serverDto({ id: 1, module: 'Linux' }), serverDto({ id: 2, module: 'hestiacp' })])

    expect(mock).toHaveBeenCalledTimes(3)
    expect(wrapper.find('[data-testid="product-form-package"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="product-form-plan"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-image"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-rebuild-image-img-ubuntu"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-rebuild-image-img-debian"]').exists()).toBe(true)
  })

  it('shows a plan by its display name when it has one, and keeps its name as the value written back', async () => {
    stubRouteTable({
      'GET /admin/servers/2/virtual-server/plans': () => json([
        { name: 'plan-17', displayName: 'Small', cpuCores: null, memoryBytes: null, diskBytes: null },
        { name: 'plan-18', displayName: null, cpuCores: null, memoryBytes: null, diskBytes: null },
      ]),
      'GET /admin/servers/2/virtual-server/images': () => json(images),
    })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], { packageName: 'plan-17' })

    const plan = wrapper.get('[data-testid="product-form-plan"]').text()
    expect(plan).toContain('Small')
    expect(plan).not.toContain('plan-17')
    expect(wrapper.findComponent({ name: 'UiSelect' }).props('options')).toEqual(
      expect.arrayContaining([expect.objectContaining({ value: 'plan-17', label: 'Small' }), expect.objectContaining({ value: 'plan-18', label: 'plan-18' })]),
    )
  })

  it('keeps the plain package field for a group with no plugin server, without asking any platform', async () => {
    const mock = stubRouteTable({})
    const wrapper = await mountFields([serverDto({ id: 1, module: 'Linux' })])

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

  /**
   * Stubs a platform with plans, images and locations.
   *
   * @returns The fetch mock.
   */
  const stubPlatformWithLocations = (): ReturnType<typeof stubRouteTable> => stubRouteTable({
    'GET /admin/servers/2/virtual-server/plans': () => json(plans),
    'GET /admin/servers/2/virtual-server/images': () => json(images),
    'GET /admin/servers/2/virtual-server/locations': () => json(locations),
  })

  it('offers no location field when the platform lists no locations', async () => {
    stubRouteTable({
      'GET /admin/servers/2/virtual-server/plans': () => json(plans),
      'GET /admin/servers/2/virtual-server/images': () => json(images),
      'GET /admin/servers/2/virtual-server/locations': () =>
        json({ type: 'PANEL_OPERATION_NOT_SUPPORTED', title: 'Refused', status: 409, detail: 'No locations.' }, 409),
    })
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })])

    expect(wrapper.find('[data-testid="product-form-plan"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="product-form-locations"]').exists()).toBe(false)
  })

  it('writes the ticked locations back, and an unticked one away', async () => {
    stubPlatformWithLocations()
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], { locationIds: ['loc-ams'] })

    await wrapper.get('[data-testid="product-form-location-loc-fra"]').trigger('click')
    expect(wrapper.emitted('update:locationIds')?.at(-1)).toEqual([['loc-ams', 'loc-fra']])

    await wrapper.get('[data-testid="product-form-location-loc-ams"]').trigger('click')
    expect(wrapper.emitted('update:locationIds')?.at(-1)).toEqual([['loc-fra']])
  })

  it('writes the client force power off switch back', async () => {
    stubPlatformWithLocations()
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })])

    const toggle = wrapper.get('[data-testid="product-form-allow-client-force-power-off"]')
    expect(toggle.attributes('aria-checked')).toBe('false')
    await toggle.trigger('click')
    expect(wrapper.emitted('update:allowClientForcePowerOff')?.at(-1)).toEqual([true])
  })

  it('offers only the plans every ticked location offers', async () => {
    stubPlatformWithLocations()
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], { locationIds: ['loc-fra'] })

    const offered = (wrapper.findComponent({ name: 'UiSelect' }).props('options') as { value: string }[]).map(option => option.value)
    expect(offered).toContain('Small')
    expect(offered).not.toContain('Large')
  })

  it('keeps a location that does not offer the chosen plan from being ticked', async () => {
    stubPlatformWithLocations()
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], { packageName: 'Large' })

    expect(wrapper.get('[data-testid="product-form-location-loc-fra"]').attributes('disabled')).toBeDefined()
    expect(wrapper.get('[data-testid="product-form-location-loc-ams"]').attributes('disabled')).toBeUndefined()
  })

  it('shows a stored location the platform no longer lists, so saving does not drop it', async () => {
    stubPlatformWithLocations()
    const wrapper = await mountFields([serverDto({ id: 2, module: 'hestiacp' })], { locationIds: ['loc-old'] })

    expect(wrapper.get('[data-testid="product-form-location-loc-old"]').attributes('aria-checked')).toBe('true')
  })
})
