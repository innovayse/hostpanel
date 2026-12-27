/**
 * Tests for the contact page against the real support store, the real support API composable and the
 * real transport, with a stub BFF answering on a real socket: the form posts through the store, the
 * consent guard runs before any request, the API's refusal and field messages are rendered as given,
 * and the contact details link to the right targets.
 *
 * @module tests/pages/contact.test
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import type { VueWrapper } from '@vue/test-utils'
import { PUBLIC_PAGE_BASE_URL, canonicalOf, mountPage, publishedSchemas, registerPageComponents, seoTags, stubPublicPageRuntime } from '~/tests/helpers/publicPage'
import type { PublicPageSpies } from '~/tests/helpers/publicPage'
import { CLASSIC_COMPONENTS } from '~/tests/helpers/classicKit'
import { loadPortalSettings, usePortalSettingsServer } from '~/tests/helpers/portalSettings'
import { until } from '~/tests/helpers/settle'
import { faqFixture } from '~/tests/helpers/storefrontFixtures'
import { StorefrontPath } from '~/tests/helpers/storefrontSection'
import { readOf, requestsTo } from '~/tests/helpers/stubRoutes'
import { PortalSettingKey } from '~/constants/portalSettingKey'
import SectionsFAQ from '~/components/sections/SectionsFAQ.vue'
import UiDropdown from '~/components/ui/UiDropdown.vue'
import { useTemplate } from '~/composables/useTemplate'
import { ContactService } from '~/types/contactservice'

const { default: Page } = await import('~/pages/contact.vue')

/** The public contact endpoint the form posts to. */
const CONTACT_PATH = '/api/contact'

/** What the stub answers, by route, and the accessor of the stub the hooks start and close around each test; a test changes the replies before it submits. */
const { replies, stub } = usePortalSettingsServer({ useTemplate })

/** Spies of the stood-in runtime, renewed before each test. */
let spies: PublicPageSpies

/**
 * Fills the form with a valid enquiry. The consent box is left for the caller.
 *
 * @param wrapper - The mounted page.
 */
const fillForm = async (wrapper: VueWrapper): Promise<void> => {
  await wrapper.find('[data-testid="contact-name"] input').setValue('Ada Lovelace')
  await wrapper.find('[data-testid="contact-email"] input').setValue('ada@example.test')
  await wrapper.find('[data-testid="contact-phone"] input').setValue('+10000000')
  await wrapper.find('[data-testid="contact-message"] textarea').setValue('I need a website')
  wrapper.findComponent(UiDropdown).vm.$emit('update:modelValue', ContactService.Support)
}

/**
 * Ticks the consent box.
 *
 * @param wrapper - The mounted page.
 */
const tickConsent = async (wrapper: VueWrapper): Promise<void> => {
  await wrapper.find('[data-testid="contact-consent"] .ui-check').trigger('click')
}

/**
 * Submits the form and waits until it reports its outcome: the request crosses a real socket, so the
 * store finishes after the page's own promise flush.
 *
 * @param wrapper - The mounted page.
 */
const submit = async (wrapper: VueWrapper): Promise<void> => {
  await wrapper.find('[data-testid="contact-form"]').trigger('submit')
  await until(
    () => wrapper.find('[data-testid="contact-success"]').exists() || wrapper.find('[data-testid="contact-error"]').exists(),
    'the form to report its outcome',
  )
}

describe('pages/contact', () => {
  beforeEach(() => {
    spies = stubPublicPageRuntime()
    registerPageComponents({ ...CLASSIC_COMPONENTS, SectionsFAQ })
    replies[readOf(StorefrontPath.Faqs)] = { body: [1, 2, 3, 4, 5, 6].map((id) => faqFixture(id)) }
    replies[`POST ${CONTACT_PATH}`] = { status: 204 }
  })

  afterEach(() => {
    vi.useRealTimers()
  })

  it('sets the page tags and publishes the contact-page structured data', async () => {
    await mountPage(Page)

    expect(seoTags(spies)).toMatchObject({ title: 'seo.contact.title' })
    expect(canonicalOf(spies)).toBe(`${PUBLIC_PAGE_BASE_URL}/contact`)
    expect(publishedSchemas(spies).some(entry => entry['@type'] === 'ContactPage')).toBe(true)
  })

  it('shows the hero and the FAQ preview', async () => {
    const wrapper = await mountPage(Page)

    expect(wrapper.find('h1').text()).toContain('contact.hero.title')
    expect(wrapper.find('h1').text()).toContain('contact.hero.titleHighlight')
    await until(() => wrapper.find('[data-testid="sections-faq"]').exists(), 'the FAQ preview to load')
    expect(wrapper.findAll('[data-testid^="ui-accordion-toggle-"]')).toHaveLength(4)
  })

  it('gives every text field its placeholder', async () => {
    const wrapper = await mountPage(Page)

    expect(wrapper.find('[data-testid="contact-name"] input').attributes('placeholder')).toBe('contact.form.placeholders.name')
    expect(wrapper.find('[data-testid="contact-email"] input').attributes('placeholder')).toBe('contact.form.placeholders.email')
    expect(wrapper.find('[data-testid="contact-phone"] input').attributes('placeholder')).toBe('contact.form.placeholders.phone')
    expect(wrapper.find('[data-testid="contact-message"] textarea').attributes('placeholder')).toBe('contact.form.placeholders.message')
  })

  it('shows the working hours the operator set and hides the row when none are set', async () => {
    await loadPortalSettings(replies, { [PortalSettingKey.ContactHours]: '08:00 - 17:00', [PortalSettingKey.ContactTimezone]: 'UTC+2' })
    const shown = await mountPage(Page)
    expect(shown.find('[data-testid="contact-hours"]').text()).toContain('08:00 - 17:00 UTC+2')

    await loadPortalSettings(replies, { [PortalSettingKey.ContactTimezone]: 'UTC+2' })
    const hidden = await mountPage(Page)
    expect(hidden.find('[data-testid="contact-hours"]').exists()).toBe(false)
  })

  it('links the operator-configured contact details to mail and phone and lists the contact channels', async () => {
    await loadPortalSettings(replies, {
      [PortalSettingKey.ContactEmail]: 'hello@acme.test',
      [PortalSettingKey.ContactPhone]: '+1 555 010 200',
      [PortalSettingKey.ContactChannels]: JSON.stringify([
        { label: 'Chat with us', icon: 'chat', url: 'https://chat.example.test/acme', hint: 'We reply within an hour' },
        { label: 'Call', icon: 'phone', url: 'tel:+15550100200' },
        { label: 'Script', icon: 'chat', url: 'javascript:alert(1)' },
      ]),
      [PortalSettingKey.ContactAddress]: '1 Example Street\nSpringfield',
      [PortalSettingKey.ContactMapUrl]: 'https://maps.example.test/embed?ll=1,2',
    })
    const wrapper = await mountPage(Page)

    expect(wrapper.find('[data-testid="contact-email-link"]').attributes('href')).toBe('mailto:hello@acme.test')
    expect(wrapper.find('[data-testid="contact-phone-link"]').attributes('href')).toBe('tel:+1555010200')
    expect(wrapper.find('[data-testid="contact-channel-0"]').attributes('href')).toBe('https://chat.example.test/acme')
    expect(wrapper.find('[data-testid="contact-channel-0"]').attributes('target')).toBe('_blank')
    expect(wrapper.find('[data-testid="contact-channel-0"]').text()).toContain('Chat with us')
    expect(wrapper.find('[data-testid="contact-channel-1"]').attributes('href')).toBe('tel:+15550100200')
    expect(wrapper.find('[data-testid="contact-channel-1"]').attributes('target')).toBeUndefined()
    // An address with a script scheme is dropped, never linked.
    expect(wrapper.find('[data-testid="contact-channel-2"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="contact-address"]').text()).toContain('1 Example Street')
    expect(wrapper.find('[data-testid="contact-map"] iframe').attributes('src')).toContain('theme=light')
    expect(wrapper.find('[data-testid="contact-map"] iframe').attributes('title')).toBe('contact.map.title')
  })

  it('makes the map follow the colour mode', async () => {
    await loadPortalSettings(replies, { [PortalSettingKey.ContactMapUrl]: 'https://maps.example.test/embed?ll=1,2' })
    stubPublicPageRuntime({ dark: true })
    const dark = await mountPage(Page)

    expect(dark.find('[data-testid="contact-map"] iframe').attributes('src')).toContain('theme=dark')
  })

  it('hides every contact item the operator has not configured', async () => {
    const wrapper = await mountPage(Page)

    expect(wrapper.find('[data-testid="contact-email-link"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="contact-phone-link"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="contact-channel-0"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="contact-map"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="contact-office"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="contact-methods"]').exists()).toBe(false)
  })

  it('links the consent text to the localised privacy page', async () => {
    const wrapper = await mountPage(Page)

    expect(wrapper.find('[data-testid="contact-privacy-link"]').attributes('href')).toBe('/en/privacy')
  })

  it('sends an empty form as is and shows every field the API names at once, the consent included', async () => {
    replies[`POST ${CONTACT_PATH}`] = {
      status: 400,
      body: {
        errors: {
          name: ['Name is required.'],
          email: ['Email is required.'],
          service: ['Service is required.'],
          message: ['Message is required.'],
          consent: ['Agree to the privacy policy.'],
        },
      },
    }
    const wrapper = await mountPage(Page)

    await submit(wrapper)

    expect(requestsTo(stub().requests, CONTACT_PATH)).toHaveLength(1)
    expect(wrapper.find('[data-testid="contact-name"]').text()).toContain('Name is required.')
    expect(wrapper.find('[data-testid="contact-email"]').text()).toContain('Email is required.')
    expect(wrapper.find('[data-testid="contact-service"]').text()).toContain('Service is required.')
    expect(wrapper.find('[data-testid="contact-message"]').text()).toContain('Message is required.')
    expect(wrapper.find('[data-testid="contact-consent-error"]').text()).toContain('Agree to the privacy policy.')
  })

  it('posts the enquiry, shows the success message and empties the form', async () => {
    const wrapper = await mountPage(Page)
    await fillForm(wrapper)
    await tickConsent(wrapper)

    await submit(wrapper)

    const [sent] = requestsTo(stub().requests, CONTACT_PATH)
    expect(sent?.method).toBe('POST')
    expect(JSON.parse(sent?.body ?? '')).toEqual(expect.objectContaining({
      name: 'Ada Lovelace',
      email: 'ada@example.test',
      phone: '+10000000',
      service: ContactService.Support,
      message: 'I need a website',
      consent: true,
    }))
    expect(wrapper.find('[data-testid="contact-success"]').text()).toContain('contact.form.success.title')
    expect(wrapper.find('[data-testid="contact-error"]').exists()).toBe(false)
    expect((wrapper.find('[data-testid="contact-name"] input').element as HTMLInputElement).value).toBe('')
  })

  it('hides the success message after five seconds', async () => {
    vi.useFakeTimers({ toFake: ['setTimeout'] })
    const wrapper = await mountPage(Page)
    await fillForm(wrapper)
    await tickConsent(wrapper)
    await submit(wrapper)
    expect(wrapper.find('[data-testid="contact-success"]').exists()).toBe(true)

    vi.advanceTimersByTime(5000)
    await flushPromises()

    expect(wrapper.find('[data-testid="contact-success"]').exists()).toBe(false)
  })

  it('shows the API sentence when the message is refused and keeps what was typed', async () => {
    replies[`POST ${CONTACT_PATH}`] = { status: 502, body: { detail: 'The inbox is not configured.' } }
    const wrapper = await mountPage(Page)
    await fillForm(wrapper)
    await tickConsent(wrapper)

    await submit(wrapper)

    expect(wrapper.find('[data-testid="contact-error"]').text()).toContain('The inbox is not configured.')
    expect(wrapper.find('[data-testid="contact-success"]').exists()).toBe(false)
    expect((wrapper.find('[data-testid="contact-name"] input').element as HTMLInputElement).value).toBe('Ada Lovelace')
  })

  it('renders the API field message under its field', async () => {
    replies[`POST ${CONTACT_PATH}`] = { status: 400, body: { errors: { email: ['Enter a valid address.'] } } }
    const wrapper = await mountPage(Page)
    await fillForm(wrapper)
    await tickConsent(wrapper)

    await submit(wrapper)

    expect(wrapper.find('[data-testid="contact-email"]').text()).toContain('Enter a valid address.')
    expect(wrapper.find('[data-testid="contact-name"]').text()).not.toContain('Enter a valid address.')
  })
})
