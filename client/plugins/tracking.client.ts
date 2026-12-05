/**
 * Analytics loader: loads the operator's analytics script once one is configured **and** the
 * visitor has accepted all cookies.
 *
 * The script address is the operator's own setting, never a literal, so an install sends its
 * visitors' data only where its operator chose. Only a plain `https:` address is loaded (the API
 * enforces the same shape; this is the second check, for an address that came from the
 * environment). Nothing is ever written inline: the script is an external element, which the
 * edge's CSP allows by the origin the operator lists in `EDGE_CLIENT_CSP_SOURCES`.
 *
 * A tag container loader (an address whose path ends in `/gtm.js`, from the vendor's host or the
 * operator's own first-party tag gateway) only runs its tags after it finds its start event on
 * `window.dataLayer`; the vendor's snippet pushes that event inline, which this loader never runs.
 * So the loader pushes the same event itself, just before it adds such a script, and adds nothing
 * for any other address. The check is on the path, not on a host, so no vendor host is named here.
 *
 * Withdrawing consent (from all cookies back to essential) removes the script element and reloads
 * the app: a script that already ran keeps its timers, listeners and globals, which only a fresh
 * page load clears, so no tracking continues after the visitor said no.
 *
 * Client-only by design: there is nothing to render on the server, and a tag that runs
 * before the visitor answered is the thing consent exists to prevent.
 *
 * @module plugins/tracking.client
 */

import { PortalSettingKey } from '~/constants/portalSettingKey'
import { CookieConsent } from '~/types/cookieconsent'

/**
 * Whether an address may be loaded as the analytics script: an absolute `https:` URL with no credentials.
 *
 * @param address - The configured address.
 * @returns True when it is safe to hand to a script element.
 */
const isLoadable = (address: string): boolean => {
  try {
    const url = new URL(address)
    return url.protocol === 'https:' && url.username === '' && url.password === ''
  }
  catch {
    return false
  }
}

/** The global queue a tag container reads its events from. */
interface TagContainerWindow {
  /** Events pushed for the container; created here when the page has none yet. */
  dataLayer?: Record<string, unknown>[]
}

/**
 * Whether an address loads a tag container that waits for its start event (a `/gtm.js` path).
 *
 * @param address - A loadable analytics address.
 * @returns True when the start event has to be pushed before the script runs.
 */
const isTagContainer = (address: string): boolean => {
  return new URL(address).pathname.endsWith('/gtm.js')
}

/**
 * Pushes a tag container's start event, which its loader needs before it runs any tag.
 */
const pushContainerStart = (): void => {
  const target = window as unknown as TagContainerWindow
  target.dataLayer = target.dataLayer ?? []
  target.dataLayer.push({ 'gtm.start': Date.now(), event: 'gtm.js' })
}

/** Loads the analytics script once an address is configured and the visitor accepted all cookies. */
export default defineNuxtPlugin({
  name: 'tracking',
  dependsOn: ['portal-settings'],
  setup() {
    const { get } = usePortalSettings()
    const { consent } = useCookieConsent()

    /** The analytics script address from the settings; empty when tracking is not configured. */
    const scriptUrl = computed(() => get(PortalSettingKey.AnalyticsScriptUrl, 'portalAnalyticsScriptUrl'))

    /** The injected script element; null while none is. */
    let loaded: HTMLScriptElement | null = null

    /** Injects the script element for the configured address, once. */
    const load = (): void => {
      if (loaded || !scriptUrl.value || !isLoadable(scriptUrl.value)) {
        return
      }

      if (isTagContainer(scriptUrl.value)) {
        pushContainerStart()
      }

      const script = document.createElement('script')
      script.async = true
      script.src = scriptUrl.value
      document.head.appendChild(script)
      loaded = script
    }

    /** Removes the injected script and reloads the app so nothing it started keeps running. */
    const unload = (): void => {
      if (!loaded) {
        return
      }
      loaded.remove()
      loaded = null
      reloadNuxtApp({ force: true })
    }

    // Immediately for a returning visitor who already agreed, and again whenever the
    // banner records an answer. `essential` and "no answer yet" both mean no tag.
    watch(consent, (value) => {
      if (value === CookieConsent.All) {
        load()
      }
      else {
        unload()
      }
    }, { immediate: true })
  },
})
