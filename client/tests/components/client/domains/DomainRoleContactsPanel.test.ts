/**
 * Unit tests for DomainRoleContactsPanel: stored and pre-filled contacts, a failed read, permissions, cancelling and
 * saving. The store, the API composables and the transport run for real against a stub BFF.
 */
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { mountClient } from '~/tests/helpers/mountClient'
import { grantPermissions } from '~/tests/helpers/grantPermissions'
import DomainRoleContactsPanel from '~/components/client/domains/DomainRoleContactsPanel.vue'
import { Permission } from '~/types/permission'
import { HttpMethod } from '~/types/httpmethod'
import { makeClientUser } from '~/tests/helpers/clientUser'
import { DOMAIN_ID, DomainAction, domainPath } from '~/tests/helpers/domainPanelPaths'
import { AccountEndpoint } from '~/tests/helpers/accountPaths'
import { bodyOf } from '~/tests/helpers/requestBody'
import { refusal, requestsTo, routeTable } from '~/tests/helpers/stubRoutes'
import type { StubRouteTable } from '~/tests/helpers/stubRoutes'
import type { StubServer } from '~/tests/helpers/stubServer'
import { startTransport } from '~/tests/helpers/stubTransport'
import { waitUntil } from '~/tests/helpers/waitUntil'

/** The BFF path of the role contacts. */
const PATH = domainPath(DomainAction.Contacts)

/** A stored contact that may be shared but not published. */
const ada = {
  firstName: 'Ada', lastName: 'Lovelace', phone: '+15550100', email: 'ada@example.com', shareWithRegistry: true, publishInWhois: false,
}

/** The stub playing the BFF. */
let stub: StubServer

/** The replies of the current test. */
let table: StubRouteTable

/**
 * Reads the input of one field of a role.
 *
 * @param wrapper - The mounted panel.
 * @param key - Role and field, such as `technical-firstName`.
 * @returns The input.
 */
const input = (wrapper: ReturnType<typeof mountClient>, key: string) =>
  wrapper.find(`[data-testid="domain-role-contact-${key}"]`)

/**
 * The value of one field of a role.
 *
 * @param wrapper - The mounted panel.
 * @param key - Role and field.
 * @returns The current value.
 */
const value = (wrapper: ReturnType<typeof mountClient>, key: string): string =>
  (input(wrapper, key).element as HTMLInputElement).value

/**
 * The saves the stub received.
 *
 * @returns The PUT requests, oldest first.
 */
const saves = () => requestsTo(stub.requests, PATH).filter(request => request.method === HttpMethod.Put)

/**
 * Mounts the panel and waits for the form.
 *
 * @returns The wrapper.
 */
const mountPanel = async () => {
  const wrapper = mountClient(DomainRoleContactsPanel, { props: { domainId: DOMAIN_ID } })
  await waitUntil(() => expect(wrapper.find('form').exists()).toBe(true))
  return wrapper
}

beforeEach(async () => {
  table = {
    [`GET ${PATH}`]: { body: { administrative: ada, technical: null, financial: null } },
    [`GET ${AccountEndpoint.Me}`]: { body: makeClientUser({ firstName: 'Linus', lastName: 'T', permissions: Permission.ManageDomainSettings }) },
  }
  stub = await startTransport(request => routeTable(table)(request))
})

afterEach(async () => {
  await stub.close()
})

describe('DomainRoleContactsPanel', () => {
  it('shows stored contacts and pre-fills the others from the profile, marked as not saved', async () => {
    const wrapper = await mountPanel()

    expect(value(wrapper, 'administrative-firstName')).toBe('Ada')
    expect(value(wrapper, 'technical-firstName')).toBe('Linus')
    expect(value(wrapper, 'financial-firstName')).toBe('Linus')
    expect(wrapper.find('[data-testid="domain-role-contacts-administrative-unsaved"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="domain-role-contacts-technical-unsaved"]').exists()).toBe(true)
  })

  it('shows the failure with a retry and no form when the read fails', async () => {
    const stored = table[`GET ${PATH}`]!
    table[`GET ${PATH}`] = refusal('Not now.')
    const wrapper = mountClient(DomainRoleContactsPanel, { props: { domainId: DOMAIN_ID } })

    await waitUntil(() => expect(wrapper.find('[data-testid="domain-role-contacts-failed"]').text()).toContain('Not now.'))
    expect(wrapper.find('form').exists()).toBe(false)

    table[`GET ${PATH}`] = stored
    await wrapper.find('[data-testid="domain-role-contacts-retry"]').trigger('click')

    await waitUntil(() => expect(value(wrapper, 'administrative-firstName')).toBe('Ada'))
  })

  it('disables the fields and offers no save without the permission', async () => {
    const wrapper = await mountPanel()

    await grantPermissions(Permission.ViewDomains)

    expect(input(wrapper, 'administrative-firstName').attributes('disabled')).toBeDefined()
    expect(wrapper.find('[data-testid="domain-role-contacts-save"]').exists()).toBe(false)
    await wrapper.find('form').trigger('submit')
    expect(saves()).toHaveLength(0)
  })

  it('restores the loaded values when Cancel is pressed', async () => {
    const wrapper = await mountPanel()
    await input(wrapper, 'administrative-firstName').setValue('Edited')

    await wrapper.find('[data-testid="domain-role-contacts-cancel"]').trigger('click')

    expect(value(wrapper, 'administrative-firstName')).toBe('Ada')
  })

  it('saves all three and shows what was stored', async () => {
    table[`PUT ${PATH}`] = { status: 204 }
    const wrapper = await mountPanel()
    table[`GET ${PATH}`] = { body: { administrative: ada, technical: { ...ada, firstName: 'Grace' }, financial: ada } }

    await wrapper.find('form').trigger('submit')

    await waitUntil(() => expect(wrapper.find('[data-testid="ui-form-success"]').exists()).toBe(true))
    expect(bodyOf(saves()[0])).toMatchObject({ administrative: ada, technical: { firstName: 'Linus' }, financial: { firstName: 'Linus' } })
    expect(value(wrapper, 'technical-firstName')).toBe('Grace')
    expect(wrapper.find('[data-testid="domain-role-contacts-technical-unsaved"]').exists()).toBe(false)
  })

  it('assumes no agreement for an unsaved contact and sends what was ticked', async () => {
    table[`PUT ${PATH}`] = { status: 204 }
    const wrapper = await mountPanel()
    const box = (key: string) => wrapper.find(`[data-testid="domain-role-contact-${key}-input"]`)

    expect((box('administrative-share').element as HTMLInputElement).checked).toBe(true)
    expect((box('technical-share').element as HTMLInputElement).checked).toBe(false)
    await box('technical-publish').setValue(true)
    await box('administrative-share').setValue(false)
    await wrapper.find('form').trigger('submit')

    await waitUntil(() => expect(saves()).toHaveLength(1))
    expect(bodyOf(saves()[0])).toMatchObject({
      administrative: { firstName: 'Ada', shareWithRegistry: false, publishInWhois: false },
      technical: { shareWithRegistry: false, publishInWhois: true },
      financial: { shareWithRegistry: false, publishInWhois: false },
    })
  })

  it('shows the refusal of a field under its role', async () => {
    table[`PUT ${PATH}`] = { status: 400, body: { data: { errors: { 'Technical.FirstName': ['Enter a first name.'] } } } }
    const wrapper = await mountPanel()

    await wrapper.find('form').trigger('submit')

    await waitUntil(() => expect(wrapper.find('[data-testid="domain-role-contacts-technical"]').text()).toContain('Enter a first name.'))
    expect(wrapper.find('[data-testid="domain-role-contacts-administrative"]').text()).not.toContain('Enter a first name.')
  })
})
