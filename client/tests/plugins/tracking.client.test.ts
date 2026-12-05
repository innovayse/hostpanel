/**
 * Tests for `plugins/tracking.client.ts`: the analytics script loads once, only with a configured
 * address and only after the visitor accepted all cookies.
 *
 * @module tests/plugins/tracking.client.test
 */

import { nextTick, ref } from 'vue'
import type { Ref } from 'vue'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { loadPortalSettings, usePortalSettingsServer } from '~/tests/helpers/portalSettings'
import { useCookieConsent } from '~/composables/useCookieConsent'
import { PortalSettingKey } from '~/constants/portalSettingKey'
import { CookieConsent } from '~/types/cookieconsent'

/** What the stub answers, by route; the hooks start the stub before each test and close it after. */
const { replies } = usePortalSettingsServer({ useCookieConsent })

/** The plugin definition. */
interface PluginDefinition {
  /** Plugin name. */
  name: string
  /** Plugins it waits for. */
  dependsOn: string[]
  /** The setup function. */
  setup: () => void
}

/** The browser's cookie the real consent composable reads; `useCookie` is the Nuxt global that hands it out. */
let consent: Ref<CookieConsent | null>

/** The stand-in for Nuxt's `reloadNuxtApp`, recording each reload. */
let reload: ReturnType<typeof vi.fn>

/** The analytics script address the operator configured. */
const SCRIPT_URL = 'https://analytics.test/tag.js?id=T-1'

/** The operator's settings the stub answers with, by their dotted key. */
let settings: Record<string, string> = {}

/**
 * Loads the plugin and runs its setup.
 *
 * @returns The plugin definition.
 */
const loadPlugin = async (): Promise<PluginDefinition> => {
  await loadPortalSettings(replies, settings)
  vi.stubGlobal('defineNuxtPlugin', (definition: PluginDefinition) => definition)
  vi.stubGlobal('useCookie', () => consent)
  vi.stubGlobal('watch', (await import('vue')).watch)
  vi.stubGlobal('reloadNuxtApp', reload)
  const plugin = (await import('~/plugins/tracking.client')).default as unknown as PluginDefinition
  plugin.setup()
  return plugin
}

/**
 * Finds the injected analytics scripts.
 *
 * @returns The script elements in `<head>`.
 */
const injected = (): HTMLScriptElement[] => {
  return Array.from(document.head.querySelectorAll<HTMLScriptElement>('script[src^="https://analytics.test/"]'))
}

beforeEach(() => {
  consent = ref<CookieConsent | null>(null)
  reload = vi.fn()
  settings = { [PortalSettingKey.AnalyticsScriptUrl]: SCRIPT_URL }
  vi.resetModules()
})

afterEach(() => {
  for (const script of injected()) {
    script.remove()
  }
  delete (window as unknown as { dataLayer?: unknown }).dataLayer
})

/**
 * Reads the events pushed for a tag container.
 *
 * @returns The page's `dataLayer`, or undefined when none was created.
 */
const dataLayer = (): Record<string, unknown>[] | undefined => {
  return (window as unknown as { dataLayer?: Record<string, unknown>[] }).dataLayer
}

describe('tracking plugin', () => {
  it('waits for the portal settings to load', async () => {
    const plugin = await loadPlugin()

    expect(plugin.name).toBe('tracking')
    expect(plugin.dependsOn).toEqual(['portal-settings'])
  })

  it('loads nothing before the visitor answered', async () => {
    await loadPlugin()

    expect(injected()).toHaveLength(0)
  })

  it('loads nothing when the visitor accepted essential cookies only', async () => {
    consent.value = CookieConsent.Essential
    await loadPlugin()

    expect(injected()).toHaveLength(0)
  })

  it('loads nothing when no address is configured', async () => {
    settings = {}
    consent.value = CookieConsent.All
    await loadPlugin()

    expect(injected()).toHaveLength(0)
  })

  it('injects the script once when all cookies are accepted', async () => {
    consent.value = CookieConsent.All
    await loadPlugin()

    expect(injected()).toHaveLength(1)
    expect(injected()[0]!.src).toBe(SCRIPT_URL)
    expect(injected()[0]!.async).toBe(true)
  })

  it('injects the script when consent is given later, and only once', async () => {
    await loadPlugin()

    consent.value = CookieConsent.All
    await nextTick()
    consent.value = CookieConsent.All
    await nextTick()

    expect(injected()).toHaveLength(1)
    expect(reload).not.toHaveBeenCalled()
  })

  it('removes the script and reloads the app when consent is withdrawn', async () => {
    consent.value = CookieConsent.All
    await loadPlugin()
    expect(injected()).toHaveLength(1)

    consent.value = CookieConsent.Essential
    await nextTick()

    expect(injected()).toHaveLength(0)
    expect(reload).toHaveBeenCalledTimes(1)
    expect(reload).toHaveBeenCalledWith({ force: true })
  })

  it('does not reload when essential is chosen and nothing was loaded', async () => {
    await loadPlugin()

    consent.value = CookieConsent.Essential
    await nextTick()

    expect(injected()).toHaveLength(0)
    expect(reload).not.toHaveBeenCalled()
  })

  it('pushes the container start event before a /gtm.js loader', async () => {
    settings = { [PortalSettingKey.AnalyticsScriptUrl]: 'https://analytics.test/gtm.js?id=C-1' }
    consent.value = CookieConsent.All
    await loadPlugin()

    expect(injected()).toHaveLength(1)
    expect(dataLayer()).toHaveLength(1)
    expect(dataLayer()![0]).toMatchObject({ event: 'gtm.js' })
    expect(typeof dataLayer()![0]!['gtm.start']).toBe('number')
  })

  it('pushes no start event for any other script', async () => {
    consent.value = CookieConsent.All
    await loadPlugin()

    expect(injected()).toHaveLength(1)
    expect(dataLayer()).toBeUndefined()
  })

  it.each([
    'http://analytics.test/tag.js',
    'javascript:alert(1)',
    '//analytics.test/tag.js',
    'https://user:pw@analytics.test/tag.js',
    'not a url',
  ])('refuses the address %s', async (address) => {
    settings = { [PortalSettingKey.AnalyticsScriptUrl]: address }
    consent.value = CookieConsent.All
    await loadPlugin()

    expect(document.head.querySelectorAll('script[async]')).toHaveLength(0)
  })
})
