/**
 * Mount tests for DomainRoleContacts: saved contacts are listed, an unsaved one reads "Not provided", each says
 * what the person agreed to, and a refused read shows the sentence with a retry.
 */
import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import DomainRoleContacts from '@/components/clients/DomainRoleContacts.vue'
import { createTestI18n } from '../../helpers/i18n'

/**
 * Mounts the card body.
 *
 * @param props - The props of the component.
 * @returns The wrapper.
 */
const mountContacts = (props: InstanceType<typeof DomainRoleContacts>['$props']) =>
  mount(DomainRoleContacts, { props, global: { plugins: [createTestI18n()] } })

describe('DomainRoleContacts', () => {
  it('lists a saved contact and says which are not provided', () => {
    const wrapper = mountContacts({
      contacts: {
        administrative: null,
        technical: {
          firstName: 'Alan', lastName: 'Turing', phone: '+1.5550000000', email: 'alan@example.com',
          shareConsentAt: null, publishInWhois: false,
        },
        financial: null,
      },
      loading: false,
      error: null,
    })

    const technical = wrapper.get('[data-testid="client-domain-contact-technical"]').text()
    expect(technical).toContain('Alan Turing')
    expect(technical).toContain('alan@example.com')
    expect(technical).toContain('+1.5550000000')
    expect(wrapper.get('[data-testid="client-domain-contact-financial"]').text()).toContain('Not provided')
  })

  it('says what each person agreed to', () => {
    const person = { firstName: 'Alan', lastName: 'Turing', phone: '+1.5550000000', email: 'alan@example.com' }
    const wrapper = mountContacts({
      contacts: {
        administrative: { ...person, shareConsentAt: '2026-05-04T10:00:00Z', publishInWhois: false },
        technical: { ...person, shareConsentAt: null, publishInWhois: true },
        financial: null,
      },
      loading: false,
      error: null,
    })

    expect(wrapper.get('[data-testid="client-domain-contact-administrative-share"]').text()).toContain('2026')
    expect(wrapper.get('[data-testid="client-domain-contact-administrative-publish"]').text()).toContain('May not be published')
    expect(wrapper.get('[data-testid="client-domain-contact-technical-share"]').text()).toContain('May not be sent')
    expect(wrapper.get('[data-testid="client-domain-contact-technical-publish"]').text()).toBe('May be published in WHOIS')
  })

  it('does not claim a contact is missing before the contacts are read', () => {
    const wrapper = mountContacts({ contacts: null, loading: true, error: null })

    expect(wrapper.text()).not.toContain('Not provided')
  })

  it('shows a refusal and asks to read again', async () => {
    const wrapper = mountContacts({ contacts: null, loading: false, error: 'Server said no' })

    await wrapper.get('[data-testid="client-domain-contacts-error-retry"]').trigger('click')

    expect(wrapper.text()).toContain('Server said no')
    expect(wrapper.emitted('retry')).toHaveLength(1)
  })
})
