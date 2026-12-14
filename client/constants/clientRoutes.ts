/**
 * The client area's well-known paths, in one place so the route middleware, the session-expiry
 * plugin and the sign-in page agree on what the login page is and which pages need no session.
 *
 * @module constants/clientRoutes
 */

import type { AccountTab } from '../types/accounttab'
import type { OrderSuccessQuery } from '../types/ordersuccessquery'

/**
 * The address the customer area used to live under. Its pages are served at the site root now;
 * an address below it is answered with a permanent redirect to the same page there, so links in
 * e-mails already sent and saved bookmarks keep working.
 */
export const LEGACY_CLIENT_AREA_PATH = '/client'

/**
 * The old client sub-paths whose page moved to a different name at the root (the public domain
 * search owns `/domains`). Every other `/client/<path>` maps to `/<path>`.
 */
export const LEGACY_CLIENT_RENAMES: Readonly<Record<string, string>> = {
  domains: 'my-domains',
}

/** The sign-in page. */
export const CLIENT_LOGIN_PATH = '/login'

/** Where a signed-in customer lands when nothing more specific was asked for. */
export const CLIENT_DASHBOARD_PATH = '/dashboard'

/** The registration page. */
export const CLIENT_REGISTER_PATH = '/register'

/** The page that starts a password reset. */
export const CLIENT_FORGOT_PASSWORD_PATH = '/forgot-password'

/** The page that completes a password reset. */
export const CLIENT_RESET_PASSWORD_PATH = '/reset-password'

/** The page that confirms an e-mail address. */
export const CLIENT_CONFIRM_EMAIL_PATH = '/confirm-email'

/** The page a sign-in address change link opens, on the new address. */
export const CLIENT_CONFIRM_EMAIL_CHANGE_PATH = '/confirm-email-change'

/** The customer's services list. */
export const CLIENT_SERVICES_PATH = '/services'

/** The customer's domains list. */
export const CLIENT_DOMAINS_PATH = '/my-domains'

/** The customer's invoices list. */
export const CLIENT_INVOICES_PATH = '/invoices'

/** The customer's credit: balance, history and the way to add funds. */
export const CLIENT_CREDIT_PATH = '/credit'

/** The page where the customer chooses how much to add to their credit balance. */
export const CLIENT_CREDIT_ADD_PATH = '/credit/add'

/** The customer's credit notes: documents that reverse part of an invoice that was already paid. */
export const CLIENT_CREDIT_NOTES_PATH = '/credit-notes'

/** The customer's support tickets list. */
export const CLIENT_TICKETS_PATH = '/tickets'

/** The customer's account page. */
export const CLIENT_ACCOUNT_PATH = '/account'

/** The older address of the page that starts a password reset. */
export const CLIENT_FORGOT_PATH = '/forgot'

/** The form that opens a new support ticket. */
export const CLIENT_TICKET_NEW_PATH = '/tickets/new'

/** The domain transfer page. */
export const CLIENT_DOMAIN_TRANSFER_PATH = '/my-domains/transfer'

/** The customer's e-mail history; forwards to the account page. */
export const CLIENT_EMAILS_PATH = '/emails'

/** The order section of the client area: the catalogue drawn inside the client shell, so ordering never leaves it. */
export const CLIENT_ORDER_PATH = '/order'

/** The hosting plans, inside the client area. */
export const CLIENT_ORDER_HOSTING_PATH = `${CLIENT_ORDER_PATH}/hosting`

/** The domain search, inside the client area. */
export const CLIENT_ORDER_DOMAINS_PATH = `${CLIENT_ORDER_PATH}/domains`

/** The checkout, inside the client area. */
export const CLIENT_CHECKOUT_PATH = `${CLIENT_ORDER_PATH}/checkout`

/**
 * Path of one product family's page inside the client area.
 *
 * @param key - The family key.
 * @returns `/order/<key>`.
 */
export const clientOrderFamilyPath = (key: string): string => `${CLIENT_ORDER_PATH}/${key}`

/** The page shown after an order was placed. */
export const CLIENT_ORDER_SUCCESS_PATH = '/order-success'

/** The Nitro route that starts the single sign-on authorisation. */
export const SSO_AUTHORIZE_PATH = '/api/portal/auth/sso/authorize'

/** The query parameter that carries the page to return to after signing in. */
export const CLIENT_REDIRECT_QUERY = 'redirect'

/**
 * The query parameter of the authorize route (`SSO_AUTHORIZE_PATH`) that names the page to return to
 * once the sign-in finishes. The links, the silent probe and the route itself all spell it here.
 */
export const RETURN_TO_QUERY = 'returnTo'

/**
 * The query parameter that asks a page to show the sign-in prompt. The sign-in callback adds it
 * when the identity provider found no session to sign the visitor in with.
 */
export const SIGN_IN_PROMPT_QUERY = 'signin'

/** The value of `SIGN_IN_PROMPT_QUERY` that shows the prompt. */
export const SIGN_IN_PROMPT_VALUE = 'required'

/**
 * The query parameter that names the account a visitor arrives for (`?authuser=<email>`), as every
 * product of a shared sign-on adds to the links it hands over. It is passed on to the identity
 * provider as `login_hint`.
 */
export const LOGIN_HINT_QUERY = 'authuser'

/**
 * The query parameter of the authorize route that names the language the sign-in pages are shown in.
 * It carries the OIDC name and is passed on to the identity provider unchanged (`ui_locales`).
 */
export const UI_LOCALES_QUERY = 'ui_locales'

/** The client pages that need no session; a path equal to one of these, or below it, is public. */
export const CLIENT_PUBLIC_ROUTES: readonly string[] = [
  CLIENT_LOGIN_PATH,
  CLIENT_REGISTER_PATH,
  CLIENT_FORGOT_PASSWORD_PATH,
  CLIENT_RESET_PASSWORD_PATH,
  CLIENT_CONFIRM_EMAIL_PATH
]

/**
 * Path of one service's detail page.
 *
 * @param id - Service id.
 * @returns `/services/<id>`.
 */
export const clientServicePath = (id: number | string): string => `${CLIENT_SERVICES_PATH}/${id}`

/** The root of the pages plugins add to the client area. */
export const CLIENT_APPS_PATH = '/apps'

/** The customer's profile page; forwards to the account page. */
export const CLIENT_PROFILE_PATH = '/profile'

/** The users who share the customer's account. */
export const CLIENT_USERS_PATH = '/users'

/** The page an invitation link opens. */
export const CLIENT_ACCEPT_INVITE_PATH = '/accept-invite'

/**
 * Every top-level page of the customer area, signed-in or not. A path equal to one of these, or
 * below it, is a client page: rendered in the browser only, kept out of search engines, and (unless
 * it is in {@link CLIENT_PUBLIC_ROUTES}) behind the session.
 */
export const CLIENT_AREA_ROUTES: readonly string[] = [
  CLIENT_DASHBOARD_PATH,
  CLIENT_SERVICES_PATH,
  CLIENT_DOMAINS_PATH,
  CLIENT_INVOICES_PATH,
  CLIENT_CREDIT_PATH,
  CLIENT_CREDIT_NOTES_PATH,
  CLIENT_TICKETS_PATH,
  CLIENT_ACCOUNT_PATH,
  CLIENT_PROFILE_PATH,
  CLIENT_USERS_PATH,
  CLIENT_EMAILS_PATH,
  CLIENT_ORDER_PATH,
  CLIENT_ORDER_SUCCESS_PATH,
  CLIENT_APPS_PATH,
  CLIENT_LOGIN_PATH,
  CLIENT_REGISTER_PATH,
  CLIENT_FORGOT_PATH,
  CLIENT_FORGOT_PASSWORD_PATH,
  CLIENT_RESET_PASSWORD_PATH,
  CLIENT_CONFIRM_EMAIL_PATH,
  CLIENT_CONFIRM_EMAIL_CHANGE_PATH,
  CLIENT_ACCEPT_INVITE_PATH,
]

/**
 * Whether an unprefixed path (no language prefix, no query) is a client page.
 *
 * @param pathname - The path as the page file names it.
 * @returns True when it equals one of {@link CLIENT_AREA_ROUTES} or lies below one.
 */
export const isClientAreaRoute = (pathname: string): boolean =>
  CLIENT_AREA_ROUTES.some(root => pathname === root || pathname.startsWith(`${root}/`))

/**
 * Path of one plugin page.
 *
 * @param pluginId - The plugin id.
 * @param pagePath - The page's path below the plugin's prefix with its parameters already filled and encoded,
 *   e.g. `sites/7`; a leading `/` is ignored.
 * @returns `/apps/<plugin>[/<path>]`, the plugin id percent-encoded.
 */
export const clientPluginPagePath = (pluginId: string, pagePath: string): string => {
  const rest = pagePath.replace(/^\/+/, '')
  const root = `${CLIENT_APPS_PATH}/${encodeURIComponent(pluginId)}`
  return rest ? `${root}/${rest}` : root
}

/**
 * Path of one service's first-time setup wizard.
 *
 * @param id - Service id.
 * @returns `/services/<id>/setup`.
 */
export const clientServiceSetupPath = (id: number | string): string => `${clientServicePath(id)}/setup`

/**
 * Path of one support ticket.
 *
 * @param id - Ticket id.
 * @returns `/tickets/<id>`.
 */
export const clientTicketPath = (id: number | string): string => `${CLIENT_TICKETS_PATH}/${id}`

/**
 * Path of one invoice.
 *
 * @param id - Invoice id.
 * @returns `/invoices/<id>`.
 */
export const clientInvoicePath = (id: number | string): string => `${CLIENT_INVOICES_PATH}/${id}`

/**
 * Path of the page that pays one invoice.
 *
 * @param id - Invoice id.
 * @returns `/invoices/<id>/pay`.
 */
export const clientInvoicePayPath = (id: number | string): string => `${clientInvoicePath(id)}/pay`

/**
 * Path of one domain's management page.
 *
 * @param id - Domain id.
 * @returns `/my-domains/<id>`.
 */
export const clientDomainPath = (id: number | string): string => `${CLIENT_DOMAINS_PATH}/${id}`

/**
 * Path of one e-mail history entry.
 *
 * @param id - E-mail id.
 * @returns `/emails/<id>`.
 */
export const clientEmailPath = (id: number | string): string => `${CLIENT_EMAILS_PATH}/${id}`

/**
 * Path of the account page opened on a tab.
 *
 * @param tab - The tab to open, an `AccountTab` value.
 * @returns `/account?tab=<tab>`.
 */
export const clientAccountTabPath = (tab: AccountTab): string => `${CLIENT_ACCOUNT_PATH}?tab=${tab}`

/**
 * Path of the order-success page for an order; every query value is encoded.
 *
 * @param query - The order number and, when known, the invoice, the domain bought and whether the order was only digital.
 * @returns `/order-success?order=<order>` plus the optional values.
 */
export const clientOrderSuccessPath = (query: OrderSuccessQuery): string => {
  const params = new URLSearchParams({ order: query.order })
  if (query.invoice) {
    params.set('invoice', String(query.invoice))
  }
  if (query.domain) {
    params.set('domain', query.domain)
  }
  if (query.action) {
    params.set('action', query.action)
  }
  if (query.digital) {
    params.set('digital', '1')
  }
  return `${CLIENT_ORDER_SUCCESS_PATH}?${params.toString()}`
}
