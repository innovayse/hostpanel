/**
 * Pinia store for the client area.
 *
 * Used **only** on client-area pages (`CLIENT_AREA_ROUTES`): these pages are behind authentication
 * and do not require SSR / SEO, so a client-side store is appropriate. `nuxt.config.ts` makes
 * the split concrete: `routeRules` sets `ssr: false` and `X-Robots-Tag: noindex` for
 * the client-area pages, `/cart/**` and `/checkout/**`. The public pages read their data through
 * `stores/catalog.ts` and `stores/content.ts` instead.
 *
 * URLs and transport belong to {@link useClientApi}; this store owns only the state, the
 * loaded/loading flags and how a failure is reported.
 *
 * @module stores/client
 */

import { defineStore } from 'pinia'
import { useClientApi } from '~/composables/apis/useClientApi'
import { Permission } from '~/types/permission'
import { PortalErrorCode, apiErrorCode, apiErrorMessage } from '~/lib/errorHandler'
import { mayPerform } from '~/utils/holdsPermission'
import { isInvoiceAwaitingPayment } from '~/utils/invoice'
import type { ClientEmail } from '~/types/clientemail'
import type { ClientUser } from '~/types/clientuser'
import type { ClientService } from '~/types/clientservice'
import type { ClientInvoice } from '~/types/clientinvoice'
import type { ClientDomain } from '~/types/clientdomain'
import type { ClientTicket } from '~/types/clientticket'
import { ServiceStatus } from '~/types/servicestatus'
import { isTicketOpen } from '~/utils/ticketOpen'

/**
 * True when the API answered that the signed-in identity has no client profile at all.
 *
 * Recognised by the backend's `code`, never by its sentence: the sentence is free to be
 * reworded or translated, and a branch that matched on English prose would go quiet the day
 * it was.
 *
 * @param err - Whatever the API composable threw.
 * @returns True when this is the "not a customer account" answer rather than a failure.
 */
const isClientProfileMissing = (err: unknown): boolean => {
  return apiErrorCode(err) === PortalErrorCode.ClientProfileNotFound
}

/**
 * Whether the call failed because the session is over.
 *
 * A 401 does not reach here until the BFF has already tried to refresh the token and failed,
 * so it means the session is genuinely gone. `apiFetch` has by then called the auth guard,
 * which clears state and starts the trip to the login page, and the reader is on their way
 * out, so a red "this section failed" beside it describes nothing they can act on. The status
 * is read rather than a code because a bare 401 carries no body to put one in.
 *
 * @param err - Whatever the API composable threw.
 * @returns True when the session expired rather than the request failing.
 */
const isSessionExpired = (err: unknown): boolean => {
  const e = err as { statusCode?: number, status?: number, response?: { status?: number } }
  return (e?.statusCode ?? e?.status ?? e?.response?.status) === 401
}

// ---------------------------------------------------------------------------
// Store
// ---------------------------------------------------------------------------

/**
 * Central store for all client area data.
 *
 * Each section (user, services, invoices, domains, tickets) has:
 * - A state array / object
 * - A `loading` flag
 * - A `fetch` action that calls the corresponding API endpoint
 * - A `loaded` flag so we don't re-fetch on every page visit
 */
export const useClientStore = defineStore('client', {
  state: () => ({
    // Every section carries an error beside its list. Without one, a failed fetch left the
    // list empty and the screens above read that as "you have nothing yet": the dashboard
    // showed 0/0/0/0 and "no products/services with us yet" to an account whose four calls
    // had all answered 400. A failure and an empty account must not look the same.

    // Set instead of the per-section errors below when the API says this account has no
    // client profile. It is one account-wide fact, not five section failures: the screens
    // render one explanation with a way out, rather than the same red alert four times over.
    clientProfileMissing: false,

    // The API's own explanation of the flag above, kept because it is what the notice
    // renders. The backend resolves it from its resources in the language Accept-Language
    // asked for, so this is already Russian or Armenian where the caller is: the portal no
    // longer keeps a translation of its own for it. Null only when the refusal carried no
    // body at all, which means the request never reached the API.
    clientProfileMessage: null as string | null,

    // ── User ──────────────────────────────────────────────────────────────
    user: null as ClientUser | null,
    userLoading: false,
    userLoaded: false,
    userError: null as string | null,

    // The identity request currently on the wire, or null when none is. Not data, the
    // request itself, so that the several callers who all ask for the identity at once
    // share one round trip instead of racing. Vue leaves a Promise in reactive state
    // untouched (`reactive()` only proxies Object/Array/Map/Set), so this is a plain
    // reference, not a proxied thenable. See {@link useClientStore.fetchUser}.
    userInflight: null as Promise<void> | null,

    // Bumped by {@link useClientStore.reset}. An identity request captures it when it starts
    // and refuses to write its answer if it has moved on since, otherwise a sign-out during
    // a request in flight would be undone by that request landing a moment later, and the
    // next sign-in would open on the previous customer's name.
    userEpoch: 0,

    // ── Services ──────────────────────────────────────────────────────────
    services: [] as ClientService[],
    servicesLoading: false,
    servicesLoaded: false,
    servicesError: null as string | null,

    // ── Invoices ──────────────────────────────────────────────────────────
    invoices: [] as ClientInvoice[],
    invoicesLoading: false,
    invoicesLoaded: false,
    invoicesError: null as string | null,

    // ── Domains ───────────────────────────────────────────────────────────
    domains: [] as ClientDomain[],
    domainsLoading: false,
    domainsLoaded: false,
    domainsError: null as string | null,

    // ── Tickets ───────────────────────────────────────────────────────────
    tickets: [] as ClientTicket[],
    ticketsLoading: false,
    ticketsLoaded: false,
    ticketsError: null as string | null,

    // ── One email (the detail page) ───────────────────────────────────────
    email: null as ClientEmail | null,
    emailLoading: false,
    emailError: null as string | null
  }),

  getters: {
    /** Full name from first + last name fields */
    fullName: (state): string =>
      state.user
        ? `${state.user.firstName} ${state.user.lastName}`.trim()
        : '',

    /**
     * Whether the signed-in person holds a permission, for sections that would otherwise send a
     * request the API is certain to refuse (a 403 per section, each one a console error).
     *
     * Answers true while the person is not loaded: with no identity there is nothing to hide
     * behind, so the section still asks and the API, which enforces the same flags, decides. It
     * also answers true for a person who acts for no account yet (see {@link mayPerform}).
     */
    mayDo: (state) => (flag: number): boolean =>
      mayPerform(state.user, flag),

    /** First letter of name for avatar */
    userInitial: (state): string => {
      if (!state.user) {
        return '?'
      }
      const name = `${state.user.firstName} ${state.user.lastName}`.trim()
      return (name || state.user.email || '?').charAt(0).toUpperCase()
    },

    /**
     * Count of invoices still awaiting payment.
     *
     * Overdue counts too, and so does a payment still in flight such as a bank transfer to make:
     * see {@link isInvoiceAwaitingPayment} for why each was added.
     */
    unpaidCount: (state): number =>
      state.invoices.filter(isInvoiceAwaitingPayment).length,

    /** Count of active services */
    activeServiceCount: (state): number =>
      state.services.filter(s => s.status === ServiceStatus.Active).length,

    /** Count of open tickets, by the same rule as the Open tab of the tickets page */
    openTicketCount: (state): number =>
      state.tickets.filter(isTicketOpen).length
  },

  actions: {
    // ── User ──────────────────────────────────────────────────────────────

    /**
     * Fetch the authenticated client's profile from the API.
     *
     * No-ops if already loaded unless `force` is true, and, the part `userLoaded` alone
     * cannot do, collapses *concurrent* callers onto a single request. Three layers ask for
     * the identity on one client-area page load: the `client-auth` plugin (through
     * {@link useAuthStore.fetchUser}, which delegates here), the `client` layout's
     * `onMounted`, and the page's own fetch. All three start before the first answer comes
     * back, so `userLoaded` is still false for every one of them and the flag stops nothing.
     * Holding the in-flight promise is what turns three round trips into one.
     *
     * What is held is the request, not a cached result: the promise is dropped as soon as it
     * settles. So the 404 a staff identity gets for having no client record is neither asked
     * for three times over nor remembered forever: a later navigation is free to ask again.
     *
     * @param force - Set true to bypass the loaded cache. A forced call also refuses to join
     * a request already in flight: it is asking for data newer than that request can carry.
     * @returns Promise that resolves once {@link user} reflects the server's answer.
     */
    async fetchUser(force = false): Promise<void> {
      if (this.userLoaded && !force) {
        return
      }
      if (this.userInflight && !force) {
        return this.userInflight
      }

      const epoch = this.userEpoch
      /** The identity request itself, shared with every caller that asks while it is in flight. */
      const request = (async (): Promise<void> => {
        this.userLoading = true
        this.userError = null
        try {
          const me = await useClientApi().fetchMe()
          if (this.userEpoch !== epoch) {
            return
          }
          this.user = me
          this.userLoaded = true
          // The identity already says whether this is a customer account, so the screens can
          // show the notice without sending requests the API is certain to refuse (each one a
          // 403 in the browser console). No API sentence exists for this path; the notice
          // falls back to its own. Set both ways: the first order creates the profile, and a
          // flag that only ever turned on kept the new customer's services hidden behind
          // "Place your first order" until a full reload (#1678).
          this.clientProfileMissing = me.hasClientProfile === false
          this.clientProfileMessage = null
        } catch (err) {
          if (this.userEpoch !== epoch) {
            return
          }
          // "Not a customer account" is a state, not a fault: it gets its own flag so
          // nothing renders it in red, and the API's own sentence is kept beside the flag
          // because that sentence is the explanation the notice shows, already in the
          // caller's language. Anything else is kept too, not swallowed: the screens read it
          // to say the section failed instead of rendering it as empty.
          if (isClientProfileMissing(err)) {
            this.clientProfileMissing = true
            this.clientProfileMessage = apiErrorMessage(err)
          } else if (!isSessionExpired(err)) {
            this.userError = apiErrorMessage(err)
          }
        } finally {
          if (this.userEpoch === epoch) {
            this.userLoading = false
          }
        }
      })()

      this.userInflight = request
      try {
        await request
      } finally {
        // Only clear the slot if a forced call has not already claimed it for a newer
        // request, otherwise the older one finishing would hide the newer one from joiners.
        if (this.userInflight === request) {
          this.userInflight = null
        }
      }
    },

    /**
     * Whether the signed-in identity is a customer account, learned from the identity itself.
     *
     * The customer-only sections wait on this before sending their request: a staff identity
     * is refused by every one of them, and a refused request is a console error in the
     * browser however calmly the store handles it. Joins the identity request already in
     * flight rather than starting another. When the identity could not be read at all this
     * answers true, so the section still tries and reports its own failure.
     *
     * @returns False when the identity is known not to be a customer account.
     */
    async isCustomerAccount(): Promise<boolean> {
      await this.fetchUser()
      return !this.clientProfileMissing
    },

    // ── Services ──────────────────────────────────────────────────────────

    /**
     * Fetch the client's hosting services.
     * No-ops if already loaded unless `force` is true.
     *
     * @param force - Set true to bypass the loaded cache
     */
    async fetchServices(force = false) {
      if (this.servicesLoaded && !force) {
        return
      }
      this.servicesLoading = true
      this.servicesError = null
      try {
        if (!(await this.isCustomerAccount())) {
          return
        }
        // A linked user who was not granted this section never asks for it; the API would refuse.
        if (!this.mayDo(Permission.ViewProductsServices)) {
          return
        }
        this.services = await useClientApi().fetchServices()
        this.servicesLoaded = true
      } catch (err) {
        // "Not a customer account" is a state, not a fault: it gets its own flag and no
        // error string, so nothing renders it in red. Anything else is kept, not swallowed:
        // the screens read it to say the section failed instead of rendering it as empty.
        if (isClientProfileMissing(err)) {
          this.clientProfileMissing = true
          this.clientProfileMessage = apiErrorMessage(err)
        } else if (!isSessionExpired(err)) {
          this.servicesError = apiErrorMessage(err)
        }
      } finally {
        this.servicesLoading = false
      }
    },

    // ── Invoices ──────────────────────────────────────────────────────────

    /**
     * Fetch the client's invoices.
     * No-ops if already loaded unless `force` is true.
     *
     * @param force - Set true to bypass the loaded cache
     */
    async fetchInvoices(force = false) {
      if (this.invoicesLoaded && !force) {
        return
      }
      this.invoicesLoading = true
      this.invoicesError = null
      try {
        if (!(await this.isCustomerAccount())) {
          return
        }
        // A linked user who was not granted this section never asks for it; the API would refuse.
        if (!this.mayDo(Permission.ViewPayInvoices)) {
          return
        }
        this.invoices = await useClientApi().fetchInvoices()
        this.invoicesLoaded = true
      } catch (err) {
        // "Not a customer account" is a state, not a fault: it gets its own flag and no
        // error string, so nothing renders it in red. Anything else is kept, not swallowed:
        // the screens read it to say the section failed instead of rendering it as empty.
        if (isClientProfileMissing(err)) {
          this.clientProfileMissing = true
          this.clientProfileMessage = apiErrorMessage(err)
        } else if (!isSessionExpired(err)) {
          this.invoicesError = apiErrorMessage(err)
        }
      } finally {
        this.invoicesLoading = false
      }
    },

    // ── Domains ───────────────────────────────────────────────────────────

    /**
     * Fetch the client's domains.
     * No-ops if already loaded unless `force` is true.
     *
     * @param force - Set true to bypass the loaded cache
     */
    async fetchDomains(force = false) {
      if (this.domainsLoaded && !force) {
        return
      }
      this.domainsLoading = true
      this.domainsError = null
      try {
        if (!(await this.isCustomerAccount())) {
          return
        }
        // A linked user who was not granted this section never asks for it; the API would refuse.
        if (!this.mayDo(Permission.ViewDomains)) {
          return
        }
        this.domains = await useClientApi().fetchDomains()
        this.domainsLoaded = true
      } catch (err) {
        // "Not a customer account" is a state, not a fault: it gets its own flag and no
        // error string, so nothing renders it in red. Anything else is kept, not swallowed:
        // the screens read it to say the section failed instead of rendering it as empty.
        if (isClientProfileMissing(err)) {
          this.clientProfileMissing = true
          this.clientProfileMessage = apiErrorMessage(err)
        } else if (!isSessionExpired(err)) {
          this.domainsError = apiErrorMessage(err)
        }
      } finally {
        this.domainsLoading = false
      }
    },

    // ── Tickets ───────────────────────────────────────────────────────────

    /**
     * Fetch the client's support tickets.
     * No-ops if already loaded unless `force` is true.
     *
     * @param force - Set true to bypass the loaded cache
     */
    async fetchTickets(force = false) {
      if (this.ticketsLoaded && !force) {
        return
      }
      this.ticketsLoading = true
      this.ticketsError = null
      try {
        if (!(await this.isCustomerAccount())) {
          return
        }
        // A linked user who was not granted this section never asks for it; the API would refuse.
        if (!this.mayDo(Permission.ViewOpenSupportTickets)) {
          return
        }
        this.tickets = await useClientApi().fetchTickets()
        this.ticketsLoaded = true
      } catch (err) {
        // "Not a customer account" is a state, not a fault: it gets its own flag and no
        // error string, so nothing renders it in red. Anything else is kept, not swallowed:
        // the screens read it to say the section failed instead of rendering it as empty.
        if (isClientProfileMissing(err)) {
          this.clientProfileMissing = true
          this.clientProfileMessage = apiErrorMessage(err)
        } else if (!isSessionExpired(err)) {
          this.ticketsError = apiErrorMessage(err)
        }
      } finally {
        this.ticketsLoading = false
      }
    },

    /**
     * Fetch all client data in parallel (for the dashboard).
     * Skips sections already loaded unless `force` is true.
     *
     * @param force - Set true to refresh all sections
     */
    async fetchAll(force = false) {
      await Promise.all([
        this.fetchUser(force),
        this.fetchServices(force),
        this.fetchInvoices(force),
        this.fetchDomains(force),
        this.fetchTickets(force)
      ])
    },

    // ── One email ─────────────────────────────────────────────────────────

    /**
     * Fetch one of the messages the system sent this account.
     *
     * @param id - Message id
     * @returns The message; null when it could not be read ({@link emailError} holds the sentence)
     */
    async loadEmail(id: string): Promise<ClientEmail | null> {
      this.emailLoading = true
      this.emailError = null
      this.email = null
      try {
        this.email = await useClientApi().fetchEmail(id)
      } catch (err) {
        if (!isSessionExpired(err)) {
          this.emailError = apiErrorMessage(err)
        }
      } finally {
        this.emailLoading = false
      }
      return this.email
    },

    /**
     * Clear all client data on logout.
     */
    reset() {
      this.clientProfileMissing = false
      this.clientProfileMessage = null
      this.user = null
      this.userLoaded = false
      this.userError = null
      // Dropped, not awaited: a sign-out must not leave the previous session's identity
      // request as something the next sign-in's callers can join and adopt the answer of.
      // Bumping the epoch disowns its answer too, for the case where it is already on the
      // wire and lands after this returns.
      this.userInflight = null
      this.userEpoch += 1
      this.userLoading = false
      this.services = []
      this.servicesLoaded = false
      this.servicesError = null
      this.invoices = []
      this.invoicesLoaded = false
      this.invoicesError = null
      this.domains = []
      this.domainsLoaded = false
      this.domainsError = null
      this.tickets = []
      this.ticketsLoaded = false
      this.ticketsError = null
      this.email = null
      this.emailError = null
    }
  }
})
