/**
 * Keeps ordering inside the client area.
 *
 * The catalogue, hosting, domain, configure and checkout pages are public storefront pages, and
 * every link to them (the top bar's Order, the dashboard's domain search, a plan card's Configure,
 * the cart's Checkout) names the public address. A signed-in customer who follows one of them from
 * the client area would land on the storefront with its own header and lose the client shell. This
 * middleware sends such a navigation to the page's twin below `/client/order` instead, which draws
 * the same page inside the client layout. Navigations that start on the storefront are left alone.
 */

import { APP_LOCALES } from '~/constants/appLocales'
import { clientOrderTwin, isClientAreaPath } from '~/composables/useOrderPath'

/** A leading language segment, e.g. `/ru` in `/ru/hosting`. */
const LOCALE_PREFIX = new RegExp(`^/(${APP_LOCALES.join('|')})(?=/|$)`)

export default defineNuxtRouteMiddleware((to, from) => {
  if (!isClientAreaPath(from.path) || isClientAreaPath(to.path)) {
    return
  }
  const prefix = to.path.match(LOCALE_PREFIX)?.[0] ?? ''
  const bare = to.path.slice(prefix.length) || '/'
  const twin = clientOrderTwin(bare)
  if (twin === bare) {
    return
  }
  return navigateTo({ path: `${prefix}${twin}`, query: to.query, hash: to.hash }, { replace: true })
})
