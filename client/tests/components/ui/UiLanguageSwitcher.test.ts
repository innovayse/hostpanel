/**
 * Unit tests for LanguageSwitcher: the current language on the trigger, the language dialog, switching and the
 * full-width trigger of the responsive layout.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ref } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { mountWithKit } from '~/tests/helpers/mountWithKit'
import { stubSwitchLocalePath } from '~/tests/helpers/runtimeStubs'
import LanguageSwitcher from '~/components/ui/UiLanguageSwitcher.vue'
import { UiLanguageLayout } from '~/utils/ui/enums'

/** The location the browser path assigns to; a hard reload cannot run in a unit test. */
const location = { href: '' }

describe('LanguageSwitcher', () => {
  beforeEach(() => {
    location.href = ''
    vi.stubGlobal('location', location)
    vi.stubGlobal('useI18n', () => ({
      t: (key: string) => key,
      locale: ref('ru'),
      locales: ref([
        { code: 'en', name: 'English' },
        { code: 'ru', name: 'Russian' },
        { code: 'hy', name: 'Armenian' },
        { code: 'de', name: 'German' },
      ]),
    }))
    stubSwitchLocalePath()
  })

  it('shows the active language on the trigger', () => {
    const wrapper = mountWithKit(LanguageSwitcher)

    const trigger = wrapper.find('[data-testid="language-switcher-trigger"]')
    expect(trigger.text()).toBe('RU')
    expect(trigger.find('img').attributes('src')).toBe('/flags/ru.svg')
  })

  it('keeps the dialog closed until the trigger is clicked', async () => {
    const wrapper = mountWithKit(LanguageSwitcher)
    expect(wrapper.find('[data-testid="language-options"]').exists()).toBe(false)

    await wrapper.find('[data-testid="language-switcher-trigger"]').trigger('click')

    expect(wrapper.find('[data-testid="language-options"]').exists()).toBe(true)
    expect(wrapper.findAll('[role="option"]')).toHaveLength(4)
    expect(wrapper.find('[data-testid="language-option-ru"]').attributes('aria-selected')).toBe('true')
    expect(wrapper.find('[data-testid="language-switcher-trigger"]').attributes('aria-expanded')).toBe('true')
  })

  it('switches to the chosen language and closes the dialog', async () => {
    const wrapper = mountWithKit(LanguageSwitcher)
    await wrapper.find('[data-testid="language-switcher-trigger"]').trigger('click')

    await wrapper.find('[data-testid="language-option-hy"]').trigger('click')
    await flushPromises()

    expect(location.href).toBe('/hy')
    expect(wrapper.find('[data-testid="language-options"]').exists()).toBe(false)
  })

  it('shows the Spanish flag beside the Spanish option', async () => {
    vi.stubGlobal('useI18n', () => ({
      t: (key: string) => key,
      locale: ref('es'),
      locales: ref([{ code: 'en', name: 'English' }, { code: 'es', name: 'Spanish' }]),
    }))
    stubSwitchLocalePath()
    const wrapper = mountWithKit(LanguageSwitcher)
    await wrapper.find('[data-testid="language-switcher-trigger"]').trigger('click')

    expect(wrapper.find('[data-testid="language-option-es"] img').attributes('src')).toBe('/flags/es.svg')
  })

  it('shows the German flag beside the German option', async () => {
    const wrapper = mountWithKit(LanguageSwitcher)
    await wrapper.find('[data-testid="language-switcher-trigger"]').trigger('click')

    expect(wrapper.find('[data-testid="language-option-de"] img').attributes('src')).toBe('/flags/de.svg')
  })

  it('shows the French flag beside the French option', async () => {
    vi.stubGlobal('useI18n', () => ({
      t: (key: string) => key,
      locale: ref('fr'),
      locales: ref([{ code: 'en', name: 'English' }, { code: 'fr', name: 'French' }]),
    }))
    stubSwitchLocalePath()
    const wrapper = mountWithKit(LanguageSwitcher)
    await wrapper.find('[data-testid="language-switcher-trigger"]').trigger('click')

    expect(wrapper.find('[data-testid="language-option-fr"] img').attributes('src')).toBe('/flags/fr.svg')
  })

  it('replaces the tinted frame with the class a screen supplies', () => {
    const classes = mountWithKit(LanguageSwitcher, { props: { triggerClass: 'h-10 rounded-xl border-line2' } })
      .find('[data-testid="language-switcher-trigger"]').classes()

    expect(classes).toEqual(expect.arrayContaining(['h-10', 'rounded-xl', 'border-line2']))
    expect(classes).not.toContain('border-primary-500/30')
  })

  it('draws the trigger as a brand-tinted outline, not a grey fill', () => {
    const classes = mountWithKit(LanguageSwitcher).find('[data-testid="language-switcher-trigger"]').classes()

    expect(classes).toEqual(expect.arrayContaining(['border-primary-500/30', 'hover:bg-primary-500/10']))
    expect(classes).not.toContain('bg-surface-hover')
  })

  it('stretches the trigger to a full-width row that names the language in the responsive layout', () => {
    const trigger = mountWithKit(LanguageSwitcher, { props: { layout: UiLanguageLayout.Responsive } })
      .find('[data-testid="language-switcher-trigger"]')

    expect(trigger.classes()).toEqual(expect.arrayContaining(['flex', 'w-full']))
    expect(trigger.classes()).not.toContain('hidden')
    expect(trigger.text()).toContain('Russian')
  })
})
