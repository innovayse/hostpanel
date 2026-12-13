/**
 * Where an ordering link leads: the public storefront page, or its twin inside the client area
 * when the visitor is already there, so a signed-in customer who orders from the client area is
 * never thrown out to the storefront.
 *
 * @module composables/useOrderPath
 */

import {
  CLIENT_AREA_PATH,
  CLIENT_CHECKOUT_PATH,
  CLIENT_ORDER_DOMAINS_PATH,
  CLIENT_ORDER_HOSTING_PATH,
  CLIENT_ORDER_PATH,
  clientOrderFamilyPath,
} from '~/constants/clientRoutes'
import {
  SITE_CHECKOUT_PATH,
  SITE_DOMAINS_PATH,
  SITE_HOSTING_PATH,
  SITE_PRODUCTS_PATH,
  siteConfigurePath,
} from '~/constants/siteRoutes'

/** The prefix every configure page shares, `/configure/<id>`. */
const CONFIGURE_PREFIX = siteConfigurePath('')

/** A path below the client area, with or without a two-letter language prefix. */
const CLIENT_AREA_PATTERN = new RegExp(`^(/[a-z]{2})?${CLIENT_AREA_PATH}(/|$)`)

/**
 * Whether a route path is inside the client area.
 *
 * @param path - The route path, language prefix included.
 * @returns True for `/client`, `/ru/client/order` and the like.
 */
export const isClientAreaPath = (path: string): boolean => CLIENT_AREA_PATTERN.test(path)

/**
 * The client-area twin of a public ordering page, with its query and hash kept.
 *
 * @param path - A public path without the language prefix, e.g. `/hosting` or `/products/vps?x=1`.
 * @returns The twin (`/client/order/hosting`, `/client/order/vps?x=1`), or the path itself when it has none.
 */
export const clientOrderTwin = (path: string): string => {
  const cut = path.search(/[?#]/)
  const base = cut === -1 ? path : path.slice(0, cut)
  const rest = cut === -1 ? '' : path.slice(cut)
  const familyPrefix = `${SITE_PRODUCTS_PATH}/`
  const exact: Record<string, string> = {
    [SITE_HOSTING_PATH]: CLIENT_ORDER_HOSTING_PATH,
    [SITE_DOMAINS_PATH]: CLIENT_ORDER_DOMAINS_PATH,
    [SITE_PRODUCTS_PATH]: CLIENT_ORDER_PATH,
    [SITE_CHECKOUT_PATH]: CLIENT_CHECKOUT_PATH,
  }
  if (exact[base]) {
    return `${exact[base]}${rest}`
  }
  if (base.startsWith(familyPrefix) && !base.slice(familyPrefix.length).includes('/')) {
    return `${clientOrderFamilyPath(base.slice(familyPrefix.length))}${rest}`
  }
  // A hosting plan's page and a plan's configure page keep their last segment.
  for (const prefix of [`${SITE_HOSTING_PATH}/`, CONFIGURE_PREFIX]) {
    if (base.startsWith(prefix) && !base.slice(prefix.length).includes('/')) {
      return `${CLIENT_ORDER_PATH}${base}${rest}`
    }
  }
  return path
}

/**
 * The ordering paths for the page on screen.
 *
 * @returns `inClientArea` and `orderPath`, which turns a public ordering path into the localized
 * address to link to: the client-area twin while the visitor is in the client area, the public page otherwise.
 */
export const useOrderPath = () => {
  /** The current route. */
  const route = useRoute()
  /** Prefixes a path with the active language. */
  const localePath = useLocalePath()

  /** Whether the page on screen is inside the client area. */
  const inClientArea = computed(() => isClientAreaPath(route.path))

  /**
   * The localized address of an ordering page.
   *
   * @param path - The public path, without the language prefix.
   * @returns Its client-area twin while in the client area, the public page otherwise.
   */
  const orderPath = (path: string): string => localePath(inClientArea.value ? clientOrderTwin(path) : path)

  return { inClientArea, orderPath }
}
