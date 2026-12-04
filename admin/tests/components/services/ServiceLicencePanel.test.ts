/**
 * Mount tests for ServiceLicencePanel: an Active or Suspended service shows the licence read live from the vendor, a Pending one
 * shows the stored address with a note and asks nobody, the status can be read again, the address can be changed through the
 * rebind dialog, and a refusal is shown in the panel's wording for a code it knows.
 */
import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import ServiceLicencePanel from '@/components/services/ServiceLicencePanel.vue'
import { ServiceStatus } from '@/types/service'
import { callOf, json } from '../../helpers/fetch'
import { mountWithApp } from '../../helpers/mount'
import { requestsOf, stubRouteTable } from '../../helpers/routes'

/** The licence as the vendor reports it. */
const licence = { productId: 'cp-1', binding: '203.0.113.9', bindingKind: 'IpAddress', status: 'Active', expiresAt: '2031-03-04T00:00:00Z' }

/**
 * Mounts the panel and lets its first read settle.
 *
 * @param serviceStatus - The service's own status.
 * @param storedBinding - The address stored with the service.
 * @returns The mounted panel.
 */
const mountPanel = async (serviceStatus: ServiceStatus = ServiceStatus.Active, storedBinding: string | null = '203.0.113.9') => {
  const wrapper = mountWithApp(ServiceLicencePanel, { props: { serviceId: 5, serviceStatus, storedBinding } })
  await flushPromises()
  return wrapper
}

describe('ServiceLicencePanel', () => {
  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('shows the binding, its kind, the status and the expiry of an active licence', async () => {
    stubRouteTable({ 'GET /provisioning/5/licence': () => json(licence) })
    const wrapper = await mountPanel()

    expect(wrapper.get('[data-testid="service-licence-binding"]').text()).toBe('203.0.113.9')
    expect(wrapper.get('[data-testid="service-licence-binding-kind"]').text()).toBe('IP address')
    expect(wrapper.get('[data-testid="service-licence-status"]').text()).toBe('Active')
    expect(wrapper.get('[data-testid="service-licence-expires"]').text()).not.toBe('Does not expire')
    expect(wrapper.find('[data-testid="service-licence-pending"]').exists()).toBe(false)
  })

  it('says a licence with no expiry does not expire', async () => {
    stubRouteTable({ 'GET /provisioning/5/licence': () => json({ ...licence, expiresAt: null }) })
    const wrapper = await mountPanel()

    expect(wrapper.get('[data-testid="service-licence-expires"]').text()).toBe('Does not expire')
  })

  it('shows the stored address and a note for a pending service, and asks the vendor nothing', async () => {
    const mock = stubRouteTable({})
    const wrapper = await mountPanel(ServiceStatus.Pending, 'host.example')

    expect(mock).not.toHaveBeenCalled()
    expect(wrapper.get('[data-testid="service-licence-binding"]').text()).toBe('host.example')
    expect(wrapper.get('[data-testid="service-licence-pending"]').text()).toContain('not issued yet')
    expect(wrapper.get('[data-testid="service-licence-refresh"]').attributes('disabled')).toBeDefined()
    expect(wrapper.get('[data-testid="service-licence-change"]').attributes('disabled')).toBeDefined()
  })

  it('reads the status again on request', async () => {
    const mock = stubRouteTable({ 'GET /provisioning/5/licence': () => json(licence) })
    const wrapper = await mountPanel()

    await wrapper.get('[data-testid="service-licence-refresh"]').trigger('click')
    await flushPromises()

    expect(requestsOf(mock)).toEqual(['GET /provisioning/5/licence', 'GET /provisioning/5/licence'])
  })

  it('shows a refused read in the panel wording for a code it knows', async () => {
    stubRouteTable({
      'GET /provisioning/5/licence': () =>
        json({ type: 'SERVICE_LICENCE_UPSTREAM_FAILED', title: 'Failed', status: 502, detail: 'Vendor said no.' }, 502),
    })
    const wrapper = await mountPanel()

    expect(wrapper.get('[data-testid="service-licence-error"]').text()).toBe('The licence vendor did not answer. Try again in a moment.')
  })

  it('binds the licence to the typed address, closes the dialog and tells the page', async () => {
    const mock = stubRouteTable({
      'GET /provisioning/5/licence': () => json(licence),
      'POST /provisioning/5/licence/rebind': () => json({ ...licence, binding: 'host.example', bindingKind: 'Hostname' }),
    })
    const wrapper = await mountPanel()

    await wrapper.get('[data-testid="service-licence-change"]').trigger('click')
    await wrapper.get('[data-testid="service-licence-rebind-input"]').setValue(' host.example ')
    await wrapper.get('[data-testid="service-licence-rebind-confirm"]').trigger('click')
    await flushPromises()

    expect(callOf(mock, 1)).toMatchObject({ method: 'POST', url: '/api/provisioning/5/licence/rebind', body: { binding: 'host.example' } })
    expect(wrapper.find('[data-testid="service-licence-rebind-dialog"]').exists()).toBe(false)
    expect(wrapper.get('[data-testid="service-licence-binding"]').text()).toBe('host.example')
    expect(wrapper.emitted('rebound')).toHaveLength(1)
  })

  it('does not send an address with spaces in it', async () => {
    const mock = stubRouteTable({ 'GET /provisioning/5/licence': () => json(licence) })
    const wrapper = await mountPanel()

    await wrapper.get('[data-testid="service-licence-change"]').trigger('click')
    await wrapper.get('[data-testid="service-licence-rebind-input"]').setValue('two words')
    await wrapper.get('[data-testid="service-licence-rebind-confirm"]').trigger('click')
    await flushPromises()

    expect(requestsOf(mock)).toEqual(['GET /provisioning/5/licence'])
    expect(wrapper.get('[data-testid="service-licence-rebind-dialog"]').text()).toContain('Enter an IP address or hostname without spaces.')
  })

  it('keeps the dialog open and shows the refusal in the panel wording when the address is taken', async () => {
    stubRouteTable({
      'GET /provisioning/5/licence': () => json(licence),
      'POST /provisioning/5/licence/rebind': () =>
        json({ type: 'PANEL_ADDRESS_TAKEN', title: 'Refused', status: 409, detail: 'Taken.' }, 409),
    })
    const wrapper = await mountPanel()

    await wrapper.get('[data-testid="service-licence-change"]').trigger('click')
    await wrapper.get('[data-testid="service-licence-rebind-input"]').setValue('198.51.100.1')
    await wrapper.get('[data-testid="service-licence-rebind-confirm"]').trigger('click')
    await flushPromises()

    expect(wrapper.get('[data-testid="service-licence-rebind-error"]').text()).toBe('Another licence already uses this address.')
    expect(wrapper.emitted('rebound')).toBeUndefined()
  })
})
