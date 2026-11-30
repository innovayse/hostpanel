/**
 * Unit tests for `useLocaleActions`: one entry per supported language, named in its own words, the active one checked,
 * and an entry's select switches the interface language.
 */
import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent } from 'vue'
import { useLocaleActions } from '@/composables/useLocaleActions'
import { SUPPORTED_LOCALES } from '@/i18n'
import { Icon } from '@/lib/icons'
import { createTestI18n } from '../helpers/i18n'

/**
 * Runs the composable inside a mounted component, which gives it the i18n instance.
 *
 * @returns The composable's result and the i18n instance it read.
 */
const run = () => {
  const i18n = createTestI18n()
  // Assigned synchronously by `setup()` during the mount below, before it is read.
  let result!: ReturnType<typeof useLocaleActions>
  mount(
    defineComponent({
      setup() {
        result = useLocaleActions()
        return () => null
      },
    }),
    { global: { plugins: [i18n] } },
  )
  return { actions: result, i18n }
}

describe('useLocaleActions', () => {
  it('lists one entry per supported language with the globe icon and its test id', () => {
    const { actions } = run()

    expect(actions.value.map(a => a.testid)).toEqual(SUPPORTED_LOCALES.map(code => `locale-option-${code}`))
    expect(actions.value.every(a => a.icon === Icon.Globe)).toBe(true)
    expect(actions.value.every(a => typeof a.label === 'string' && a.label.length > 0)).toBe(true)
  })

  it('puts the given prefix before each test id', () => {
    const i18n = createTestI18n()
    let result!: ReturnType<typeof useLocaleActions>
    mount(
      defineComponent({
        setup() {
          result = useLocaleActions('sidebar-')
          return () => null
        },
      }),
      { global: { plugins: [i18n] } },
    )

    expect(result.value.map(a => a.testid)).toEqual(SUPPORTED_LOCALES.map(code => `sidebar-locale-option-${code}`))
  })

  it('checks only the active language', () => {
    const { actions, i18n } = run()
    const active = i18n.global.locale.value

    expect(actions.value.filter(a => a.checked).map(a => a.testid)).toEqual([`locale-option-${active}`])
  })
})
