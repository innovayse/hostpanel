/**
 * Unit tests for ServiceNotices: the labelled notices region, the pending-cancellation banner with
 * its type, and the setup banner.
 */
import { describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import ServiceNotices from '~/components/client/services/ServiceNotices.vue'
import UiAlert from '~/components/ui/UiAlert.vue'
import { CancellationType } from '~/types/cancellationtype'
import { makeClientService } from '~/tests/helpers/clientServiceFixture'
import type { ClientService } from '~/types/clientservice'
import { ServiceStatus } from '~/types/servicestatus'
import { TrialStatus } from '~/types/trialstatus'
import { UiAlertVariant } from '~/utils/ui/enums'
import { clientServiceSetupPath } from '~/constants/clientRoutes'

/**
 * Builds a service in a status.
 *
 * @param status - The status.
 * @returns A service.
 */
const service = (status: ServiceStatus): ClientService => makeClientService({ status })

describe('ServiceNotices', () => {
  it.each([
    [TrialStatus.Active, 'client.services.trial.notice'],
    [TrialStatus.AwaitingPayment, 'client.services.trial.awaitingNotice']
  ])('speaks of a trial that is %s', (trialStatus, words) => {
    const wrapper = mountClient(ServiceNotices, { props: { service: makeClientService({ status: ServiceStatus.Active, trialStatus }), serviceId: '4', cancelStatus: { pending: false } } })

    expect(wrapper.get('[data-testid="service-trial-notice"]').text()).toContain(words)
  })

  it('shows nothing for an ordinary active service', () => {
    const wrapper = mountClient(ServiceNotices, { props: { service: service(ServiceStatus.Active), serviceId: '4', cancelStatus: { pending: false } } })

    expect(wrapper.find('[data-testid="service-cancel-pending"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-setup-required"]').exists()).toBe(false)
  })

  it('leaves the notices region out when no notice shows', () => {
    const wrapper = mountClient(ServiceNotices, { props: { service: service(ServiceStatus.Active), serviceId: '4', cancelStatus: { pending: false } } })

    expect(wrapper.find('[data-testid="service-notices"]').exists()).toBe(false)
  })

  it('shows a pending cancellation as a warning, not an error', () => {
    const wrapper = mountClient(ServiceNotices, { props: { service: service(ServiceStatus.Active), serviceId: '4', cancelStatus: { pending: true, type: CancellationType.Immediate } } })

    const banner = wrapper.findAllComponents(UiAlert).find((alert) => alert.attributes('data-testid') === 'service-cancel-pending')
    expect(banner?.props('variant')).toBe(UiAlertVariant.Warning)
  })

  it('groups the notices in one region named by its heading', () => {
    const wrapper = mountClient(ServiceNotices, { props: { service: service(ServiceStatus.Pending), serviceId: '4', cancelStatus: { pending: true, type: CancellationType.Immediate } } })

    const region = wrapper.find('[data-testid="service-notices"]')
    expect(region.element.tagName).toBe('SECTION')
    const headingId = region.attributes('aria-labelledby')
    expect(headingId).toBeTruthy()
    const heading = region.find(`[id="${headingId}"]`)
    expect(heading.text()).toBe('client.services.noticesHeading')
    expect(region.find('[data-testid="service-cancel-pending"]').exists()).toBe(true)
    expect(region.find('[data-testid="service-setup-required"]').exists()).toBe(true)
  })

  it('renders the notices as static content, not live announcements', () => {
    const wrapper = mountClient(ServiceNotices, { props: { service: service(ServiceStatus.Pending), serviceId: '4', cancelStatus: { pending: true, type: CancellationType.Immediate } } })

    expect(wrapper.find('[data-testid="service-cancel-pending"]').attributes('role')).toBeUndefined()
    expect(wrapper.find('[data-testid="service-setup-required"]').attributes('role')).toBeUndefined()
  })

  it.each([
    [CancellationType.Immediate, 'client.services.cancelImmediate'],
    [CancellationType.EndOfBillingPeriod, 'client.services.cancelEndOfPeriod'],
  ])('names the %s cancellation', (type, key) => {
    const wrapper = mountClient(ServiceNotices, { props: { service: service(ServiceStatus.Active), serviceId: '4', cancelStatus: { pending: true, type } } })

    expect(wrapper.find('[data-testid="service-cancel-pending"]').text()).toContain(key)
  })

  it('shows the pending notice without a type when the API sent an unknown one', () => {
    const cancelStatus = { pending: true, type: 'Something' as CancellationType }
    const wrapper = mountClient(ServiceNotices, { props: { service: service(ServiceStatus.Active), serviceId: '4', cancelStatus } })

    const banner = wrapper.find('[data-testid="service-cancel-pending"]')
    expect(banner.exists()).toBe(true)
    expect(banner.text()).not.toContain('client.services.cancelImmediate')
    expect(banner.text()).not.toContain('client.services.cancelEndOfPeriod')
  })

  it('offers to withdraw an open end-of-period cancellation and names the end date', () => {
    const ending = makeClientService({ endsAtPeriodEnd: true, endsAt: '2026-12-01T00:00:00Z' })
    const wrapper = mountClient(ServiceNotices, { props: { service: ending, serviceId: '4', cancelStatus: { pending: true, type: CancellationType.EndOfBillingPeriod } } })

    expect(wrapper.find('[data-testid="service-withdraw"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-cancel-pending"]').text()).toContain('client.services.endsNotice')
  })

  it('offers no withdrawal of an immediate cancellation', () => {
    const wrapper = mountClient(ServiceNotices, { props: { service: service(ServiceStatus.Active), serviceId: '4', cancelStatus: { pending: true, type: CancellationType.Immediate } } })

    expect(wrapper.find('[data-testid="service-withdraw"]').exists()).toBe(false)
  })

  it('says a service set to end at its period end ends, with no request to withdraw', () => {
    const ending = makeClientService({ endsAtPeriodEnd: true, endsAt: '2026-12-01T00:00:00Z' })
    const wrapper = mountClient(ServiceNotices, { props: { service: ending, serviceId: '4', cancelStatus: { pending: false } } })

    expect(wrapper.find('[data-testid="service-ends-notice"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-withdraw"]').exists()).toBe(false)
  })

  it('sends a pending service to its setup wizard', () => {
    const wrapper = mountClient(ServiceNotices, { props: { service: service(ServiceStatus.Pending), serviceId: '4', cancelStatus: { pending: false } } })

    expect(wrapper.find('[data-testid="service-setup-required"]').exists()).toBe(true)
    expect(wrapper.find('[data-testid="service-complete-setup"]').attributes('href')).toBe(clientServiceSetupPath(4))
  })

  it('asks for no setup of a pending digital service, which has nothing to set up', () => {
    const wrapper = mountClient(ServiceNotices, { props: { service: makeClientService({ status: ServiceStatus.Pending, isDigital: true }), serviceId: '4', cancelStatus: { pending: false } } })

    expect(wrapper.find('[data-testid="service-setup-required"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="service-notices"]').exists()).toBe(false)
  })
})
