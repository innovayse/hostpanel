/**
 * Stub of the C# backend for the hostpanel client's e2e suite.
 *
 * The storefront is server-rendered: the plan list, the settings and the TLD table are fetched
 * by the Nuxt server (Nitro), not by the browser, so `page.route` can never see them. A real
 * HTTP server standing in for the backend is therefore the only mock that covers both the SSR
 * calls and the BFF calls the browser makes: the whole `browser -> Nitro BFF -> backend` path
 * stays real and only the outermost hop is replaced. This follows the testing rule: what is
 * stubbed is what the client does not own, as a real HTTP server.
 *
 * Playwright starts it as the first `webServer` entry (see `playwright.config.ts`); the Nuxt
 * server is started with `API_URL` pointing here.
 *
 * Besides the backend routes it exposes eight test-only endpoints:
 * - `GET  /__e2e/requests`: every request received so far (method, path, body and the
 *   `X-Language` it carried), so a spec can assert that a form submission really reached the
 *   backend with the right body and in the right language;
 * - `POST /__e2e/script`: scripts one route to answer a given status (and problem body) until
 *   the next reset: a refused form, a session that expired, a backend that is down;
 * - `POST /__e2e/settings`: overrides one public portal setting (the template, the theme) until
 *   the next reset, so a spec can render the storefront in each template;
 * - `POST /__e2e/demo`: switches demo mode on; it is off by default, so only the spec that covers
 *   the demo banner and the sign-in hint turns it on, until the next reset;
 * - `POST /__e2e/slides`: switches the home-page slides on; the feed is empty by default (the home shows the
 *   text hero), so only the spec that covers the slider turns them on, until the next reset;
 * - `POST /__e2e/plugin-stage`: moves the fake plugin's staged version on (`{ "version": 15 }`) behind a page that still shows
 *   the old one, until the next reset;
 * - `POST /__e2e/plugin-slots`: lists fake plugin widgets per slot (`{ "client.dashboard.cards": ["ok"] }`) until
 *   the next reset; every slot is empty by default;
 * - `POST /__e2e/email-verified`: sets whether the signed-in address reads as confirmed (it does by default),
 *   so only the spec for the verification banner turns it off, until the next reset;
 * - `POST /__e2e/account`: overrides fields of the signed-in person's account (`GET /api/auth/me`), such as
 *   `clientPermissions` or `clientId`, so a spec can sign in a member without a permission or a first-time buyer, until the next reset;
 * - `POST /__e2e/gateways`: adds the hosted card gateway to the gateway list (`GET /api/payment-methods`), with `plain: true` a hosted gateway that cannot store credentials beside it, and, with
 *   `bankTransfer: false`, takes the bank transfer off it, and with `bankTransferDetailsEmpty: true` makes its bank details all empty; only bank transfer is offered by default, so only the specs for the
 *   saved methods and the invoice payment turn the card on, until the next reset;
 * - `POST /__e2e/reset`: clears the log, the scripted answers, the settings overrides, demo mode and
 *   everything a spec changed: tickets, profile, services, the domain, payment methods, contacts,
 *   the team, the saved payment methods, the hosted gateway and the two-factor flag.
 *
 * Anything it does not know answers 404 with a problem+json body, exactly as the real API
 * does for an unknown route, so a missing fixture shows up as a visible failure and not as a
 * silently empty page.
 *
 * @module e2e/support/stub-backend
 */
import { createServer } from 'node:http'
import {
  ACCESS_TOKEN,
  ACCOUNT,
  ANNOUNCEMENT,
  BANK_TRANSFER_DETAILS,
  BUNDLE,
  BUNDLE_ORDER_TOTAL,
  EMPTY_BANK_TRANSFER_DETAILS,
  CREDIT,
  CREDIT_NOTES,
  FAQS,
  LOCATIONS,
  PARTNERS,
  PROJECTS,
  SLIDES,
  TESTIMONIALS,
  BAD_CONTACT_EMAIL,
  BAD_CONTACT_EMAIL_MESSAGE,
  CLIENT,
  CLIENT_CREDENTIALS,
  TWO_FACTOR_CREDENTIALS,
  TWO_FACTOR_LOGIN_CODE,
  TWO_FACTOR_PENDING_TOKEN,
  DEMO_ACCOUNTS,
  DEMO_RESET_IN_MS,
  CURRENCIES,
  DEPARTMENTS,
  TOP_UP_INVOICE_ID,
  DOMAIN,
  DOMAIN_PRODUCT,
  DOMAIN_NAMESERVERS,
  DOMAIN_ORDER,
  EPP_CODE,
  GATEWAY_DECLINED_INVOICE,
  GATEWAY_METHODS,
  GATEWAY_PAID_INVOICE,
  GATEWAY_PAGE_URL,
  GATEWAY_PENDING_INVOICE,
  HOSTED_GATEWAY,
  PLAIN_GATEWAY,
  STORED_CARD_DEFAULT,
  STORED_CARD_NEW,
  STORED_CARD_OTHER,
  STORED_SESSION_ID,
  INVOICE,
  KB_ARTICLES,
  ORDER,
  ORDER_DECLINED_ID,
  PRODUCT_GROUPS,
  HOSTING_SPECIFICATIONS,
  productsIn,
  PUBLIC_SETTINGS,
  SEEDED_CONTACT,
  SEEDED_TICKET,
  SEEDED_TICKET_THREAD,
  SERVICE,
  SERVICE_INVOICE,
  PANEL_LOGIN_DETAILS,
  PANEL_PLUGIN,
  PANEL_SSO_URL,
  SERVICE_MANAGED,
  SERVICE_PANEL,
  SERVICE_PANEL_BY_HAND,
  SERVICE_VIRTUAL_SERVER,
  SERVICE_CERTIFICATE,
  SERVICE_CERTIFICATE_ISSUED,
  CERTIFICATE_PRODUCT_DOMAIN,
  CERTIFICATE_PRODUCT_ORGANIZATION,
  CERTIFICATE_FILES,
  SSH_ACCESS,
  SERVICE_PENDING,
  SERVICE_SUSPENDED,
  STUB_PORT,
  TAKEN_DOMAIN,
  TAKEN_EMAIL,
  TAKEN_EMAIL_MESSAGE,
  TEAM_MEMBER,
  TEAM_OWNER,
  TLD_PRICING,
  TLD_PRICING_AMD,
  REGISTRANT_CONTACT,
  WHOIS_RECORD,
  TWO_FACTOR,
  TWO_FACTOR_REFUSED,
  VIRTUAL_SERVER_ACTIONS,
  VIRTUAL_SERVER_CONSOLE_URL,
  VIRTUAL_SERVER_IMAGES,
  VIRTUAL_SERVER_PASSWORD,
  VIRTUAL_SERVER_USAGE,
  PLUGIN_CHAT_PAUSE_MS,
  PLUGIN_FRAME_ORIGIN,
  PLUGIN_CHAT_REPLY,
  PLUGIN_ID,
  PLUGIN_SITE,
  pluginPage,
  pluginUi,
  SLOT_PLUGIN_ID,
  SLOT_SLOW_VIEW_DELAY_MS,
  SLOT_WIDGET_VIEWS,
  SERVICE_TRIAL,
  STARTED_TRIAL_ID,
} from './fixtures.mjs'

/**
 * One request the stub has served.
 *
 * @typedef {object} LoggedRequest
 * @property {string} method HTTP method.
 * @property {string} path Path without the query string.
 * @property {unknown} body Parsed JSON body, or `null` when there was none.
 * @property {string} language The `X-Language` header the request carried, or an empty string.
 */

/**
 * An answer a spec scripted for one route.
 *
 * @typedef {object} ScriptedAnswer
 * @property {string} method HTTP method of the scripted route.
 * @property {string} path Path of the scripted route.
 * @property {number} status HTTP status to answer.
 * @property {string} [code] Error code carried in the problem body's `type`.
 * @property {string} [detail] The sentence carried in the problem body's `detail`.
 * @property {Record<string, string[]>} [errors] Field messages of a 400 `VALIDATION_ERROR`.
 */

/**
 * One ticket the stub holds.
 *
 * @typedef {object} StubTicket
 * @property {Record<string, unknown>} row The ticket as the list endpoint returns it.
 * @property {string} message The opening message.
 * @property {Record<string, unknown>[]} replies The conversation after the opening message.
 */

/** @type {LoggedRequest[]} Every request received since the last reset. */
const received = []

/** @type {Map<string, ScriptedAnswer>} Scripted answers, keyed `METHOD /path`, cleared on reset. */
const scripted = new Map()

/**
 * Builds the ticket the stub starts with, so a reset can restore it.
 *
 * @returns {StubTicket[]} A fresh list holding the seeded ticket.
 */
const seedTickets = () => [
  {
    row: { ...SEEDED_TICKET },
    message: SEEDED_TICKET_THREAD.message,
    replies: SEEDED_TICKET_THREAD.replies.map((reply) => ({ ...reply })),
  },
]

/** @type {StubTicket[]} The tickets the client area lists; specs create and reply to them. */
let tickets = seedTickets()

/** @type {Map<string, string>} Public settings a spec overrode, keyed by setting key; cleared on reset. */
const settingOverrides = new Map()

/** The account `GET /api/auth/me` answers; a spec overrides fields of it, a reset restores it. */
let account = { ...ACCOUNT }

/** Whether the stub reports a demo; off by default, a spec turns it on, a reset turns it off. */
let demoEnabled = false

/** Whether the gateway list also offers the hosted card gateway; off by default, a spec turns it on, a reset turns it off. */
let hostedGatewayEnabled = false

/** Whether the gateway list also offers the hosted gateway without stored credentials; off by default, a spec turns it on, a reset turns it off. */
let plainGatewayEnabled = false

/** Whether the gateway list offers the bank transfer; on by default, a spec turns it off, a reset turns it on. */
let bankTransferEnabled = true

/** Whether the bank transfer's details are all empty (the operator set none); off by default, a spec turns it on, a reset turns it off. */
let bankTransferDetailsEmpty = false

/**
 * The bank details the stub answers for the transfer waiting on {@link INVOICE}.
 *
 * @returns {typeof BANK_TRANSFER_DETAILS} The filled-in details, or the empty ones when a spec asked for them.
 */
const currentBankTransferDetails = () => (bankTransferDetailsEmpty ? EMPTY_BANK_TRANSFER_DETAILS : BANK_TRANSFER_DETAILS)

/** The credit balance of the signed-in client, which applying credit to {@link INVOICE} lowers; a reset restores it. */
let creditBalance = CREDIT.balance

/** The credit applied to {@link INVOICE} so far; a reset clears it. */
let invoiceCredit = 0

/**
 * The invoice as the stub reads it now: waiting for a transfer once chosen, and net of the credit applied to it.
 *
 * @returns {typeof INVOICE} The invoice.
 */
const currentInvoice = () => ({
  ...INVOICE,
  status: bankTransferChosen ? 'PaymentPending' : INVOICE.status,
  isBankTransferPending: bankTransferChosen,
  credit: invoiceCredit,
  total: INVOICE.total - invoiceCredit,
  amountDue: INVOICE.amountDue - invoiceCredit,
})

/** Whether the signed-in client has chosen the bank transfer for {@link INVOICE}, which then reads as PaymentPending; a reset clears it. */
let bankTransferChosen = false

/**
 * Builds the saved payment methods the stub starts with, so a reset can restore them.
 *
 * @returns {Record<string, unknown>[]} A fresh list: a default card and a second card.
 */
const seedStoredMethods = () => [{ ...STORED_CARD_DEFAULT }, { ...STORED_CARD_OTHER }]

/** @type {Record<string, unknown>[]} The client's saved payment methods; a save, a revoke or a default change edits it, a reset restores it. */
let storedMethods = seedStoredMethods()

/** Whether the stub serves home-page slides; off by default, a spec turns it on, a reset turns it off. */
let slidesEnabled = false

/** @type {Record<string, string[]>} Widget ids each slot lists, by slot id; empty, so no slot output, until a spec scripts it. */
let pluginSlots = {}

/** Whether the stub reports the signed-in address as confirmed; on by default, a spec turns it off, a reset turns it on. */
let emailVerified = true

/** @type {Record<string, unknown>} The signed-in customer's profile; a saved edit changes it, a reset restores it. */
let profile = { ...CLIENT }

/**
 * Builds the services the stub starts with, so a reset can restore them.
 *
 * @returns {Record<string, unknown>[]} A fresh list: the one on a free trial, the set-up service with a domain, the set-up one without, the one that needs setup, the suspended one, the one on a plugin served server, the one whose panel cannot sign anybody in and the virtual server.
 */
const seedServices = () => [{ ...SERVICE }, { ...SERVICE_MANAGED }, { ...SERVICE_PENDING }, { ...SERVICE_SUSPENDED }, { ...SERVICE_PANEL }, { ...SERVICE_PANEL_BY_HAND }, { ...SERVICE_VIRTUAL_SERVER }, { ...SERVICE_CERTIFICATE }, { ...SERVICE_CERTIFICATE_ISSUED }, { ...SERVICE_TRIAL }]

/**
 * Builds a certificate as `CertificateDetailsDto` carries it.
 *
 * @param {number} serviceId The service the certificate belongs to.
 * @param {Record<string, unknown>} fields Fields that differ from an unconfigured certificate.
 * @returns {Record<string, unknown>} The certificate.
 */
const certificateOf = (serviceId, fields) => ({
  serviceId,
  status: 'AwaitingConfiguration',
  productCode: 'tls',
  product: CERTIFICATE_PRODUCT_DOMAIN,
  termMonths: 12,
  commonName: null,
  sans: [],
  dcvMethod: null,
  approverEmail: null,
  organizationName: null,
  validationSteps: [],
  hasCertificate: false,
  serialNumber: null,
  notBefore: null,
  notAfter: null,
  failureCode: null,
  submittedAt: null,
  checkedAt: null,
  provisioningRef: null,
  previousProvisioningRef: null,
  ...fields,
})

/**
 * The certificates the stub starts with: one that waits for its order (organization validated, so the order asks for
 * the organization) and one that is issued.
 *
 * @returns {Record<number, Record<string, unknown>>} The certificates by service id.
 */
const seedCertificates = () => ({
  [SERVICE_CERTIFICATE.id]: certificateOf(SERVICE_CERTIFICATE.id, { product: CERTIFICATE_PRODUCT_ORGANIZATION }),
  [SERVICE_CERTIFICATE_ISSUED.id]: certificateOf(SERVICE_CERTIFICATE_ISSUED.id, {
    status: 'Issued',
    commonName: 'example.com',
    sans: ['www.example.com'],
    dcvMethod: 'Email',
    approverEmail: 'admin@example.com',
    hasCertificate: true,
    serialNumber: CERTIFICATE_FILES.serialNumber,
    notBefore: CERTIFICATE_FILES.notBefore,
    notAfter: CERTIFICATE_FILES.notAfter,
  }),
})

/** @type {Record<number, Record<string, unknown>>} The certificates by service id; an order and a reissue change them, a reset restores them. */
let certificates = seedCertificates()

/** @type {Record<string, unknown>[]} The customer's services; a finished setup gives one a control-panel user, a reset restores them. */
let services = seedServices()

/** @type {Record<string, unknown>} The registered domain; the switches and edits change it, a reset restores it. */
let domainState = { ...DOMAIN }

/**
 * Builds the nameservers the domain starts with, so a reset can restore them.
 *
 * @returns {{ id: number, host: string }[]} A fresh list.
 */
const seedNameservers = () => DOMAIN_NAMESERVERS.map((nameserver) => ({ ...nameserver }))

/** @type {{ id: number, host: string }[]} The domain's nameservers. */
let nameservers = seedNameservers()

/**
 * The domain as the backend answers it: the stored state with its current nameservers inside
 * `management`, where `MyDomainDto` carries them.
 *
 * @returns {Record<string, unknown>} The domain.
 */
const domainView = () => ({ ...domainState, management: { ...DOMAIN.management, nameservers } })

/** @type {Record<string, unknown>[]} The account's contacts; an add, an edit and a removal change them. */
let contacts = [{ ...SEEDED_CONTACT }]

/** @type {Record<string, unknown>[]} The account's team; a removal changes it. */
let team = [{ ...TEAM_OWNER }, { ...TEAM_MEMBER }]

/** @type {string} The power state of the virtual server; a start, a stop and a reboot change it, a reset restores it. */
let virtualServerState = 'Running'

/** @type {Record<string, unknown>[]} SSH keys of the managed service; an add and a revoke change them, a reset empties them. */
let sshKeys = []

/** Running number that makes each stub SSH key id unique. */
let lastSshKey = 0

/** @type {number} Last contact id handed out, so a created contact gets a fresh one. */
let lastContactId = Number(SEEDED_CONTACT.id)

/**
 * The public settings as the backend serves them: the fixture list with the spec's overrides applied.
 *
 * @returns {{ key: string, value: string }[]} The settings, overridden values replacing the fixture ones.
 */
const publicSettings = () => [
  ...PUBLIC_SETTINGS.filter((setting) => !settingOverrides.has(setting.key)),
  ...[...settingOverrides.entries()].map(([key, value]) => ({ key, value })),
]

/**
 * Reads and parses a JSON request body.
 *
 * @param {import('node:http').IncomingMessage} req The incoming request.
 * @returns {Promise<unknown>} The parsed body, or `null` when it is empty or not JSON.
 */
const readJson = async (req) => {
  const chunks = []
  for await (const chunk of req) {
    chunks.push(chunk)
  }
  const text = Buffer.concat(chunks).toString('utf8')
  if (!text) {
    return null
  }
  try {
    return JSON.parse(text)
  } catch {
    return null
  }
}

/**
 * Writes a JSON response.
 *
 * @param {import('node:http').ServerResponse} res The response to write.
 * @param {number} status HTTP status code.
 * @param {unknown} payload Value serialised as the body; `undefined` sends no body.
 * @param {string} [type] Content type, `application/json` unless an error body asks for problem+json.
 */
const send = (res, status, payload, type = 'application/json') => {
  if (payload === undefined) {
    res.writeHead(status)
    res.end()
    return
  }
  res.writeHead(status, { 'Content-Type': type })
  res.end(JSON.stringify(payload))
}

/**
 * Builds one page of a list in the backend's `PaginatedList` shape: every row on the first page.
 *
 * @template T
 * @param {T[]} items The rows.
 * @param {number} pageSize The page size the caller asked for.
 * @returns {{ items: T[], pageNumber: number, pageSize: number, totalCount: number, totalPages: number }} The page.
 */
const firstPage = (items, pageSize) => ({
  items,
  pageNumber: 1,
  pageSize,
  totalCount: items.length,
  totalPages: items.length === 0 ? 0 : 1,
})

/**
 * Writes the backend's `ErrorResponse` shape (problem+json) the BFF knows how to forward.
 *
 * @param {import('node:http').ServerResponse} res The response to write.
 * @param {number} status HTTP status code.
 * @param {string} code Machine-readable error code, carried in `type`.
 * @param {string} detail The human sentence, carried in `detail`.
 * @param {Record<string, string[]>} [errors] Field messages, carried in `errors`.
 */
const sendProblem = (res, status, code, detail, errors) => {
  send(res, status, { type: code, title: detail, status, detail, ...(errors ? { errors } : {}) }, 'application/problem+json')
}

/** @type {string} The fake plugin site's status; publishing sets it, a reset restores it. */
let pluginSiteStatus = PLUGIN_SITE.status

/** @type {{ stage: number, live: number }} The fake plugin's staged and live versions; a reset restores them. */
let pluginVersions = { stage: 14, live: 13 }

/**
 * Streams the fake plugin's chat reply: one `delta` per piece with a pause between them, then `done`, keeping the
 * response open until the last event, so a spec sees the reply grow while the stream runs (only an unbuffered path
 * end to end allows that) and a stop ends it early.
 *
 * @param {import('node:http').ServerResponse} res The response.
 * @returns {Promise<void>} Resolves when the stream ended or the browser left.
 */
const streamPluginChat = async (res) => {
  res.writeHead(200, { 'Content-Type': 'text/event-stream', 'Cache-Control': 'no-cache', 'X-Accel-Buffering': 'no' })
  for (const text of PLUGIN_CHAT_REPLY) {
    if (res.destroyed) {
      return
    }
    res.write(`event: delta\ndata: ${JSON.stringify({ text })}\n\n`)
    await new Promise(resolve => setTimeout(resolve, PLUGIN_CHAT_PAUSE_MS))
  }
  res.end('event: done\ndata: {}\n\n')
}

/**
 * Answers the fake app plugin `acme-sites`: the plugin index, the page lookup by address, and the plugin's own
 * routes, including a streamed chat reply. Labels arrive already localised, as the real API sends them.
 *
 * @param {string} method HTTP method.
 * @param {string} path Request path without the query string.
 * @param {import('node:http').ServerResponse} res The response to write.
 * @param {URLSearchParams} query The request's query string; the page lookup reads `path`.
 * @param {string} language The request's `X-Language`.
 * @param {Record<string, unknown> | null} body Parsed JSON body, or `null`; the staged publish reads the version it was given.
 * @returns {boolean} True when the route was handled.
 */
const routePlugin = (method, path, res, query, language, body) => {
  const own = `/api/client/plugins/${PLUGIN_ID}`
  if (method === 'GET' && path === '/api/client/plugins/ui') {
    send(res, 200, pluginUi(language))
    return true
  }
  // Plugin slots: the index lists the scripted widgets; a widget view answers its fixture, or the API's one 404.
  const slotIndex = method === 'GET' ? /^\/api\/client\/plugins\/slots\/([a-z.]+)$/.exec(path) : null
  if (slotIndex) {
    const slotId = slotIndex[1]
    const widgets = (pluginSlots[slotId] ?? []).map((id, order) => ({
      pluginId: SLOT_PLUGIN_ID, id, view: `views/${id}.json`, title: `Widget ${id}`, order,
      contextKeys: slotId === 'client.service.tabs' ? ['serviceId'] : [],
    }))
    send(res, 200, { slotId, widgets })
    return true
  }
  const slotWidget = method === 'GET'
    ? /^\/api\/client\/plugins\/slots\/([a-z.]+)\/widgets\/([a-z0-9-]+)\/([a-z0-9_-]+)$/.exec(path)
    : null
  if (slotWidget) {
    const [, slotId, pluginId, widgetId] = slotWidget
    const view = SLOT_WIDGET_VIEWS[widgetId]
    if (pluginId !== SLOT_PLUGIN_ID || !view || !(pluginSlots[slotId] ?? []).includes(widgetId)) {
      sendProblem(res, 404, 'PLUGIN_SLOT_WIDGET_VIEW_NOT_FOUND', 'This widget is not available.')
      return true
    }
    const answer = { pluginId, id: widgetId, title: `Widget ${widgetId}`, externalOrigins: [], view }
    if (widgetId === 'slow') {
      // Answered late on purpose: the client must show its neutral note at 5 s, not wait for this.
      setTimeout(() => send(res, 200, answer), SLOT_SLOW_VIEW_DELAY_MS)
      return true
    }
    send(res, 200, answer)
    return true
  }
  // The page lookup by address (#643). Every refusal is the same 404, whatever the cause, as the API answers it.
  const lookup = /^\/api\/client\/plugins\/ui\/([^/]+)\/pages\/by-path$/.exec(path)
  if (method === 'GET' && lookup) {
    const view = lookup[1] === PLUGIN_ID ? pluginPage(query.get('path') ?? '', language) : null
    if (view) {
      send(res, 200, view)
    } else {
      sendProblem(res, 404, 'PLUGIN_PAGE_NOT_FOUND', 'This plugin page does not exist.')
    }
    return true
  }
  // A provisioning plugin's backups tab (#1357): the plugin answers for the managed service on screen. The stub cannot prove
  // that a plugin's route reaches only the caller's own service, the C# tests of the route do.
  if (method === 'GET' && path === `${own}/backups/${SERVICE_MANAGED.id}`) {
    send(res, 200, { status: 'Protected' })
    return true
  }
  if (method === 'GET' && path === `${own}/sites`) {
    send(res, 200, [{ id: PLUGIN_SITE.id, name: PLUGIN_SITE.name, status: pluginSiteStatus }])
    return true
  }
  if (method === 'GET' && path === `${own}/stage/state`) {
    send(res, 200, { publishVersion: pluginVersions.stage, publishLabel: `Publish version ${pluginVersions.stage}`, live: `Version ${pluginVersions.live}` })
    return true
  }
  // Publishes only the version the caller saw: a body naming another one is refused and nothing changes.
  if (method === 'POST' && path === `${own}/stage/publish`) {
    if (body?.expectedVersion !== pluginVersions.stage) {
      sendProblem(res, 409, 'PLUGIN_STAGE_CHANGED', 'The staged version changed. Check the new version, then publish again.')
      return true
    }
    pluginVersions.live = pluginVersions.stage
    send(res, 200, { message: `Version ${pluginVersions.live} is published.` })
    return true
  }
  if (method === 'GET' && path === `${own}/workspace/site`) {
    send(res, 200, { previewUrl: `${PLUGIN_FRAME_ORIGIN}/__e2e/frame`, release: 'r4' })
    return true
  }
  if (method === 'GET' && path === `${own}/sites/${PLUGIN_SITE.id}`) {
    send(res, 200, { status: pluginSiteStatus })
    return true
  }
  if (method === 'POST' && path === `${own}/sites/${PLUGIN_SITE.id}/publish`) {
    pluginSiteStatus = 'published'
    send(res, 204)
    return true
  }
  if (method === 'POST' && path === `${own}/settings`) {
    send(res, 200, { message: 'Saved.' })
    return true
  }
  if (method === 'POST' && path === `${own}/sites/${PLUGIN_SITE.id}/chat`) {
    void streamPluginChat(res)
    return true
  }
  return false
}

/**
 * Answers one backend route, or `false` when the stub has no fixture for it.
 *
 * @param {string} method HTTP method.
 * @param {string} path Request path without the query string.
 * @param {unknown} body Parsed JSON body, or `null`.
 * @param {import('node:http').ServerResponse} res The response to write.
 * @param {URLSearchParams} [query] The request's query string, read by the routes that filter, page or price by `currency`.
 * @param {string} [language] The request's `X-Language`, read by the routes that answer localised texts.
 * @returns {boolean} True when the route was handled.
 */
const route = (method, path, body, res, query = new URLSearchParams(), language = 'en') => {
  const isGet = method === 'GET'

  // The server's lookup behind a preview's selection: it knows one element, labels it itself and leaves any other claim out.
  if (method === 'POST' && path === `/api/client/plugins/${PLUGIN_ID}/workspace/selection`) {
    const asked = body?.ids ?? []
    send(res, 200, { releaseId: 'r4', items: asked.filter(id => id === 'pages.0.title').map(id => ({ id, label: 'Server label' })) })
    return true
  }
  if (path.startsWith('/api/client/plugins/') && routePlugin(method, path, res, query, language, body)) {
    return true
  }

  // Public storefront data: read by the Nuxt server while rendering.
  if (isGet && path === '/api/settings/public') {
    send(res, 200, publicSettings())
    return true
  }
  if (isGet && path === '/api/currencies') {
    send(res, 200, CURRENCIES)
    return true
  }
  if (isGet && path === '/api/public/product-groups') {
    send(res, 200, PRODUCT_GROUPS)
    return true
  }
  if (isGet && path === '/api/public/products/domain') {
    // Like the real endpoint: the id of the active product whose type is Domain.
    send(res, 200, { id: DOMAIN_PRODUCT.id })
    return true
  }
  if (isGet && path === '/api/public/products') {
    // Like the real endpoint: `productId` selects one product, `groupId` one group, repeated `groupIds` several groups,
    // none of them the whole catalogue; a product must satisfy every filter given.
    const groupIds = query.getAll('groupIds').map(Number)
    const groupId = query.get('groupId')
    const productId = query.get('productId')
    const wanted = productsIn(query.get('currency'))
      .filter((product) => groupIds.length === 0 || groupIds.includes(product.groupId))
      .filter((product) => groupId === null || String(product.groupId) === groupId)
      .filter((product) => productId === null || String(product.id) === productId)
    send(res, 200, wanted)
    return true
  }
  // What the configure page reads next to the product: a plain product lets the client choose no location and asks for
  // nothing beyond the cycle.
  if (isGet && /^\/api\/public\/products\/\d+\/locations$/.test(path)) {
    send(res, 200, [])
    return true
  }
  if (isGet && /^\/api\/public\/products\/\d+\/order-requirements$/.test(path)) {
    send(res, 200, { sshKeyRequired: false })
    return true
  }
  if (isGet && path === '/api/public/product-bundles') {
    send(res, 200, [BUNDLE])
    return true
  }
  if (isGet && path === '/api/product-features') {
    send(res, 200, query.get('groupId') === '1' || query.get('gid') === '1' ? HOSTING_SPECIFICATIONS : [])
    return true
  }
  if (isGet && path === '/api/domains/tld-pricing') {
    send(res, 200, query.get('currency') === 'AMD' ? TLD_PRICING_AMD : TLD_PRICING)
    return true
  }
  if (method === 'POST' && path === '/api/domains/check') {
    const domain = String(body?.domain ?? '')
    send(res, 200, {
      domain,
      available: domain !== TAKEN_DOMAIN,
      status: domain === TAKEN_DOMAIN ? 'unavailable' : 'available',
    })
    return true
  }
  if (isGet && path === '/api/announcements/published') {
    send(res, 200, firstPage([ANNOUNCEMENT], Number(query.get('pageSize') ?? 10)))
    return true
  }
  if (isGet && path.startsWith('/api/public/announcements/')) {
    if (path === `/api/public/announcements/${ANNOUNCEMENT.id}`) {
      send(res, 200, ANNOUNCEMENT)
    } else {
      sendProblem(res, 404, 'NOT_FOUND', 'Announcement not found.')
    }
    return true
  }
  if (isGet && path === '/api/knowledgebase/categories') {
    const counts = new Map()
    for (const article of KB_ARTICLES) {
      counts.set(article.category, (counts.get(article.category) ?? 0) + 1)
    }
    send(res, 200, [...counts.entries()]
      .sort(([a], [b]) => a.localeCompare(b))
      .map(([name, articleCount]) => ({ name, articleCount })))
    return true
  }
  if (isGet && path === '/api/knowledgebase/articles') {
    const category = (query.get('category') ?? '').toLowerCase()
    const search = (query.get('search') ?? '').toLowerCase()
    const items = KB_ARTICLES
      .filter((a) => !category || a.category.toLowerCase() === category)
      .filter((a) => !search || a.title.toLowerCase().includes(search) || a.content.toLowerCase().includes(search))
      .map((a) => ({ id: a.id, title: a.title, excerpt: a.content.replace(/<[^>]*>/g, ' ').trim(), category: a.category }))
    send(res, 200, firstPage(items, Number(query.get('pageSize') ?? 100)))
    return true
  }
  if (isGet && path.startsWith('/api/knowledgebase/')) {
    const article = KB_ARTICLES.find((a) => `/api/knowledgebase/${a.id}` === path)
    if (article) {
      send(res, 200, article)
    } else {
      sendProblem(res, 404, 'NOT_FOUND', 'Article not found.')
    }
    return true
  }
  if (isGet && path === '/api/departments') {
    send(res, 200, DEPARTMENTS)
    return true
  }
  if (isGet && path === '/api/payment-methods') {
    const offered = bankTransferEnabled ? GATEWAY_METHODS : []
    const hosted = hostedGatewayEnabled ? [...offered, HOSTED_GATEWAY] : offered
    send(res, 200, plainGatewayEnabled ? [...hosted, PLAIN_GATEWAY] : hosted)
    return true
  }

  // Contact form: the backend answers 204 and the BFF relays it; one address is refused
  // with a field error so the form's refusal path can be driven.
  if (method === 'POST' && path === '/api/contact') {
    if (body?.email === BAD_CONTACT_EMAIL) {
      sendProblem(res, 400, 'VALIDATION_ERROR', 'Validation failed.', { email: [BAD_CONTACT_EMAIL_MESSAGE] })
    } else {
      send(res, 204)
    }
    return true
  }

  // Registration and password recovery (local auth mode); one address is refused with a field error.
  if (method === 'POST' && path === '/api/auth/register') {
    if (body?.email === TAKEN_EMAIL) {
      sendProblem(res, 400, 'VALIDATION_ERROR', 'Validation failed.', { email: [TAKEN_EMAIL_MESSAGE] })
    } else {
      send(res, 200, { userId: 'u-e2e' })
    }
    return true
  }
  if (method === 'POST' && path === '/api/auth/forgot-password') {
    send(res, 200, 'ok')
    return true
  }

  // Email verification: status read and the authenticated resend (204, no body).
  if (isGet && path === '/api/auth/email-verified') {
    send(res, 200, { verified: emailVerified })
    return true
  }
  if (method === 'POST' && path === '/api/auth/confirm-email') {
    send(res, 200, 'ok')
    return true
  }
  if (method === 'POST' && path === '/api/auth/resend-verification') {
    send(res, 204)
    return true
  }

  // Storefront content the operator manages: anonymous, read by the Nuxt server while rendering.
  if (isGet && path === '/api/public/faqs') {
    send(res, 200, FAQS)
    return true
  }
  if (isGet && path === '/api/public/testimonials') {
    send(res, 200, TESTIMONIALS)
    return true
  }
  if (isGet && path === '/api/public/partners') {
    send(res, 200, PARTNERS)
    return true
  }
  if (isGet && path === '/api/public/locations') {
    send(res, 200, LOCATIONS)
    return true
  }
  if (isGet && path === '/api/public/projects') {
    send(res, 200, PROJECTS)
    return true
  }

  // Demo mode: anonymous, off unless a spec switched it on; the next reset is always DEMO_RESET_IN_MS from now.
  if (isGet && path === '/api/slides') {
    send(res, 200, slidesEnabled ? SLIDES : [])
    return true
  }
  if (isGet && path === '/api/public/demo') {
    send(res, 200, { enabled: demoEnabled, nextResetAt: new Date(Date.now() + DEMO_RESET_IN_MS).toISOString(), accounts: DEMO_ACCOUNTS })
    return true
  }

  // Sign-in (local auth mode).
  if (method === 'POST' && path === '/api/auth/login') {
    const ok = body?.email === CLIENT_CREDENTIALS.email && body?.password === CLIENT_CREDENTIALS.password
    const needsCode = body?.email === TWO_FACTOR_CREDENTIALS.email && body?.password === TWO_FACTOR_CREDENTIALS.password
    if (needsCode) {
      // A two-factor account gets the challenge, not a session.
      send(res, 200, { twoFactorRequired: true, pendingToken: TWO_FACTOR_PENDING_TOKEN })
    } else if (ok) {
      send(res, 200, { accessToken: ACCESS_TOKEN, expiresIn: 900 })
    } else {
      sendProblem(res, 401, 'INVALID_CREDENTIALS', 'Invalid email or password.')
    }
    return true
  }

  // Second sign-in step: the challenge token plus the one accepted code finish the sign-in.
  if (method === 'POST' && path === '/api/auth/2fa-login') {
    if (body?.pendingToken === TWO_FACTOR_PENDING_TOKEN && body?.code === TWO_FACTOR_LOGIN_CODE) {
      send(res, 200, { accessToken: ACCESS_TOKEN, expiresIn: 900 })
    } else {
      sendProblem(res, 401, 'TWO_FACTOR_CODE_UNAUTHORIZED', TWO_FACTOR_REFUSED)
    }
    return true
  }

  // Client area: the stub trusts any bearer; the specs do not test authorisation here.
  if (isGet && path === '/api/auth/me') {
    send(res, 200, account)
    return true
  }
  if (isGet && path === '/api/clients/me') {
    send(res, 200, profile)
    return true
  }
  if (method === 'POST' && path === '/api/me/services/trial') {
    services.push({ ...SERVICE_TRIAL, id: STARTED_TRIAL_ID, productId: Number(body?.productId), trialDaysLeft: 14 })
    send(res, 201, STARTED_TRIAL_ID)
    return true
  }
  if (isGet && path === '/api/me/services') {
    send(res, 200, services)
    return true
  }
  // A panel that cannot sign anybody in: the sign-in answers "not supported" and its login details answer how to sign in by hand.
  const panelByHandMatch = path.match(/^\/api\/me\/services\/(\d+)\/(panel-sso|panel-login)$/)
  if (isGet && panelByHandMatch && Number(panelByHandMatch[1]) === SERVICE_PANEL_BY_HAND.id) {
    if (panelByHandMatch[2] === 'panel-login') {
      send(res, 200, PANEL_LOGIN_DETAILS)
    } else {
      sendProblem(res, 409, 'PANEL_OPERATION_NOT_SUPPORTED', 'The panel does not offer single sign on.')
    }
    return true
  }
  // The panel sign-in: the one generic route every panel answers through, and the icon of the plugin that serves the server.
  const panelSsoMatch = path.match(/^\/api\/me\/services\/(\d+)\/panel-sso$/)
  if (isGet && panelSsoMatch) {
    send(res, 200, { url: PANEL_SSO_URL })
    return true
  }
  // The virtual server of one service: what it offers, its usage and images, the power actions, a rebuild, a root password and a
  // console. Any other service is not a virtual server, so it offers nothing and refuses the actions as the API does.
  const serverMatch = path.match(/^\/api\/me\/services\/(\d+)\/server\/([a-z-]+)$/)
  if (serverMatch) {
    const [, serviceId, action] = serverMatch
    if (isGet && action === 'capabilities') {
      send(res, 200, Number(serviceId) === SERVICE_VIRTUAL_SERVER.id ? { isVirtualServer: true, actions: VIRTUAL_SERVER_ACTIONS } : { isVirtualServer: false, actions: [] })
      return true
    }
    if (Number(serviceId) !== SERVICE_VIRTUAL_SERVER.id) {
      sendProblem(res, 409, 'SERVICE_NOT_VIRTUAL_SERVER', 'This service is not a virtual server.')
      return true
    }
    if (isGet && action === 'usage') {
      send(res, 200, { state: virtualServerState, ...VIRTUAL_SERVER_USAGE })
      return true
    }
    if (isGet && action === 'images') {
      send(res, 200, VIRTUAL_SERVER_IMAGES)
      return true
    }
    if (method === 'POST' && (action === 'start' || action === 'stop' || action === 'reboot')) {
      virtualServerState = action === 'stop' ? 'Stopped' : 'Running'
      send(res, 204)
      return true
    }
    if (method === 'POST' && action === 'rebuild') {
      if (!VIRTUAL_SERVER_IMAGES.some((image) => image.id === body?.imageId)) {
        sendProblem(res, 409, 'PANEL_IMAGE_UNKNOWN', 'The platform does not know the chosen image.')
        return true
      }
      send(res, 200, { password: VIRTUAL_SERVER_PASSWORD })
      return true
    }
    if (method === 'POST' && action === 'root-password') {
      send(res, 200, { password: VIRTUAL_SERVER_PASSWORD })
      return true
    }
    if (method === 'POST' && action === 'console') {
      send(res, 200, { url: VIRTUAL_SERVER_CONSOLE_URL, expiresAt: new Date(Date.now() + 5 * 60 * 1000).toISOString() })
      return true
    }
  }
  if (isGet && [PANEL_PLUGIN.id, PLUGIN_ID].some(id => path === `/api/me/plugins/${id}/icon`)) {
    // Raw bytes: `send` would serialise the markup as a JSON string.
    res.writeHead(200, { 'Content-Type': 'image/svg+xml' })
    res.end('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 8 8"><rect width="8" height="8" fill="#1d4ed8"/></svg>')
    return true
  }
  if (isGet && path === '/api/me/domains') {
    send(res, 200, [domainView()])
    return true
  }
  if (method === 'PATCH' && path === '/api/clients/me') {
    profile = { ...profile, firstName: body?.firstName ?? profile.firstName }
    send(res, 200, profile)
    return true
  }

  // Support tickets: kept in memory so a created ticket and a reply show up on the next read.
  if (isGet && path === '/api/me/tickets') {
    send(res, 200, tickets.map((ticket) => ticket.row))
    return true
  }
  if (method === 'POST' && path === '/api/me/tickets') {
    const id = 900 + tickets.length
    const department = DEPARTMENTS.find((d) => String(d.id) === String(body?.departmentId))
    tickets.push({
      row: {
        ...SEEDED_TICKET,
        id,
        departmentName: department?.name ?? null,
        createdAt: '2030-02-02T10:00:00Z',
        subject: String(body?.subject ?? ''),
        priority: String(body?.priority ?? 'Medium'),
        replyCount: 0,
        lastReplyAt: null,
      },
      message: String(body?.message ?? ''),
      replies: [],
    })
    send(res, 200, { id })
    return true
  }
  const ticketMatch = path.match(/^\/api\/me\/tickets\/(\d+)(\/reply)?$/)
  if (ticketMatch) {
    const ticket = tickets.find((t) => String(t.row.id) === ticketMatch[1])
    if (!ticket) {
      sendProblem(res, 404, 'NOT_FOUND', 'Ticket not found.')
      return true
    }
    if (method === 'POST' && ticketMatch[2]) {
      ticket.replies.push({
        id: ticket.replies.length + 100,
        message: String(body?.message ?? ''),
        // The backend names the author from the signed-in caller, never from the body.
        authorName: 'Test Client',
        isStaffReply: false,
        createdAt: '2030-02-02T12:00:00Z',
      })
      send(res, 204)
      return true
    }
    if (isGet && !ticketMatch[2]) {
      send(res, 200, {
        id: ticket.row.id,
        subject: ticket.row.subject,
        message: ticket.message,
        status: ticket.row.status,
        priority: ticket.row.priority,
        departmentId: 1,
        departmentName: ticket.row.departmentName,
        createdAt: ticket.row.createdAt,
        replies: ticket.replies,
        rating: null,
        feedbackComment: null,
        feedbackAt: null,
      })
      return true
    }
  }
  if (isGet && path === '/api/me/invoices') {
    send(res, 200, [currentInvoice()])
    return true
  }
  if (isGet && path === `/api/me/invoices/${INVOICE.id}`) {
    send(res, 200, currentInvoice())
    return true
  }
  // Credit: the balance with the limits of one top-up and the history; adding funds raises a top-up invoice inside the limits.
  if (isGet && path === '/api/me/credit') {
    send(res, 200, { ...CREDIT, balance: creditBalance })
    return true
  }
  if (method === 'POST' && path === '/api/me/credit/top-ups') {
    const amount = Number(body?.amount)
    if (!(amount >= CREDIT.topUpMinimum && amount <= CREDIT.topUpMaximum)) {
      sendProblem(res, 400, 'CREDIT_TOP_UP_AMOUNT_OUT_OF_RANGE', 'E2E: the amount is outside the range allowed for adding funds.')
      return true
    }
    send(res, 201, TOP_UP_INVOICE_ID)
    return true
  }
  // Credit notes: the notes issued to the client, and the PDF of one of them as a download (a note of someone else is a 404).
  if (isGet && path === '/api/me/credit-notes') {
    send(res, 200, CREDIT_NOTES)
    return true
  }
  const noteDownload = /^\/api\/me\/credit-notes\/(\d+)\/pdf$/.exec(path)
  if (isGet && noteDownload) {
    const note = CREDIT_NOTES.find(n => String(n.id) === noteDownload[1])
    if (!note) {
      sendProblem(res, 404, 'CREDIT_NOTE_NOT_FOUND', 'E2E: the credit note was not found.')
      return true
    }
    res.writeHead(200, {
      'content-type': 'application/pdf',
      'content-disposition': `attachment; filename="credit-note-${note.number}.pdf"`,
      'cache-control': 'private, no-store'
    })
    res.end('%PDF-1.4 e2e')
    return true
  }
  // Applying credit to the invoice lowers the balance and what the invoice owes; more than either is refused.
  if (method === 'POST' && path === `/api/me/invoices/${INVOICE.id}/credit`) {
    const amount = Number(body?.amount)
    if (!(amount > 0) || amount > creditBalance) {
      sendProblem(res, 400, 'CLIENT_CREDIT_INSUFFICIENT', 'E2E: there is not enough credit on the balance.')
      return true
    }
    creditBalance -= amount
    invoiceCredit += amount
    send(res, 204)
    return true
  }
  // Bank transfer: choosing it moves the invoice to waiting and answers the bank details; reading the details is refused until then.
  if (method === 'POST' && path === `/api/me/invoices/${INVOICE.id}/bank-transfer`) {
    bankTransferChosen = true
    send(res, 200, currentBankTransferDetails())
    return true
  }
  if (isGet && path === `/api/me/invoices/${INVOICE.id}/bank-transfer`) {
    if (bankTransferChosen) {
      send(res, 200, currentBankTransferDetails())
    } else {
      sendProblem(res, 409, 'INVOICE_BANK_TRANSFER_NOT_PENDING', 'E2E: no bank transfer is waiting on this invoice.')
    }
    return true
  }
  // Hosted-gateway return: the invoice id picks the outcome (an unknown id is a 404, so the page cannot tell); the state is spelled as the API sends its enum.
  const gatewayMatch = path.match(/^\/api\/me\/invoices\/(\d+)\/gateway-payment\/complete$/)
  if (method === 'POST' && gatewayMatch) {
    const outcome = { [GATEWAY_PAID_INVOICE]: 'Paid', [GATEWAY_PENDING_INVOICE]: 'Pending', [GATEWAY_DECLINED_INVOICE]: 'Declined' }[gatewayMatch[1]]
    if (outcome) {
      send(res, 200, { state: outcome })
    } else {
      sendProblem(res, 404, 'NOT_FOUND', 'Invoice not found.')
    }
    return true
  }
  // Hosted-gateway start: the stub answers the address of the bank's page; the id of an unknown invoice is a 404.
  const gatewayStartMatch = path.match(/^\/api\/me\/invoices\/(\d+)\/gateway-payment\/start$/)
  if (method === 'POST' && gatewayStartMatch) {
    if (gatewayStartMatch[1] === String(INVOICE.id)) {
      send(res, 200, { redirectUrl: GATEWAY_PAGE_URL, kind: 'Redirect', formPost: null })
    } else {
      sendProblem(res, 404, 'NOT_FOUND', 'Invoice not found.')
    }
    return true
  }
  if (method === 'POST' && path === '/api/auth/accept-invite') {
    send(res, 200, { success: true })
    return true
  }
  // Order placement: the order, its invoice and the token that proves the order is the caller's.
  if (method === 'POST' && path === '/api/orders') {
    send(res, 200, body?.bundleId === BUNDLE.id ? { ...ORDER, total: BUNDLE_ORDER_TOTAL } : ORDER)
    return true
  }
  // Hosted-gateway payment of a placed order: start answers the address of the bank's page; the return check
  // reports the placed order as paid and the declined fixture order as declined (the order id picks the outcome).
  const orderGatewayMatch = path.match(/^\/api\/orders\/(\d+)\/gateway-payment\/(start|complete)$/)
  if (method === 'POST' && orderGatewayMatch) {
    if (orderGatewayMatch[2] === 'start') {
      send(res, 200, { redirectUrl: GATEWAY_PAGE_URL, kind: 'Redirect', formPost: null })
    } else if (orderGatewayMatch[1] === String(ORDER.orderId)) {
      send(res, 200, { state: 'Paid', orderNumber: `ORD-${ORDER.orderId}` })
    } else if (orderGatewayMatch[1] === String(ORDER_DECLINED_ID)) {
      send(res, 200, { state: 'Declined' })
    } else {
      sendProblem(res, 404, 'NOT_FOUND', 'Order not found.')
    }
    return true
  }

  return routeManagement(method, path, body, res)
}

/**
 * Answers the routes of the client area's management screens: one service, one domain, the
 * account's contacts, team and two-factor.
 *
 * @param {string} method HTTP method.
 * @param {string} path Request path without the query string.
 * @param {unknown} body Parsed JSON body, or `null`.
 * @param {import('node:http').ServerResponse} res The response to write.
 * @returns {boolean} True when the route was handled.
 */
const routeManagement = (method, path, body, res) => {
  const isGet = method === 'GET'

  // SSH keys of one service: the access summary, the list, an add and a revoke. Only the managed
  // service offers them; the real backend resolves server, port and account from the service.
  const sshMatch = path.match(/^\/api\/me\/services\/(\d+)\/ssh(?:\/keys(?:\/([^/]+))?)?$/)
  if (sshMatch) {
    const service = services.find((s) => String(s.id) === sshMatch[1])
    if (!service) {
      sendProblem(res, 404, 'SERVICE_NOT_FOUND', 'No such client service.')
      return true
    }
    if (isGet && path.endsWith('/ssh')) {
      send(res, 200, { ...SSH_ACCESS, username: service.username, connectCommand: `ssh -p ${SSH_ACCESS.port} ${service.username}@${SSH_ACCESS.hostname}` })
      return true
    }
    if (isGet && path.endsWith('/ssh/keys')) {
      send(res, 200, sshKeys.map((key) => Object.fromEntries(Object.entries(key).filter(([name]) => name !== 'blob'))))
      return true
    }
    if (method === 'POST' && path.endsWith('/ssh/keys')) {
      const blob = String(body?.publicKey ?? '').split(' ')[1] ?? ''
      if (!String(body?.publicKey ?? '').startsWith('ssh-ed25519 ')) {
        sendProblem(res, 400, 'SSH_KEY_INVALID', 'The key is not a valid ED25519 public key.')
        return true
      }
      if (sshKeys.some((k) => k.blob === blob)) {
        sendProblem(res, 409, 'SSH_KEY_ALREADY_INSTALLED', 'This key is already installed on the service.')
        return true
      }
      lastSshKey += 1
      const key = {
        keyId: `00000000-0000-4000-8000-${String(lastSshKey).padStart(12, '0')}`,
        label: String(body?.label ?? ''),
        fingerprint: `SHA256:e2e-fingerprint-${lastSshKey}`,
        // The addresses the key may be used from; a key added by the client works from anywhere, so none (SshKeyDto.AllowedFrom).
        allowedFrom: [],
        createdAt: '2026-10-27T00:00:00Z',
        syncState: 'Installed',
        isStale: false,
        presentOnServer: true,
      }
      sshKeys = [...sshKeys, { ...key, blob }]
      send(res, 201, key)
      return true
    }
    if (method === 'DELETE' && sshMatch[2]) {
      if (!sshKeys.some((k) => k.keyId === sshMatch[2])) {
        sendProblem(res, 404, 'SSH_KEY_NOT_FOUND', 'No such SSH key.')
        return true
      }
      sshKeys = sshKeys.filter((k) => k.keyId !== sshMatch[2])
      send(res, 204)
      return true
    }
  }

  // The TLS certificate of one service: the read, the first order, a reissue and the issued files. A service that is
  // not a certificate answers the API's own refusal, which the panel turns into no panel at all.
  const certificateMatch = path.match(/^\/api\/me\/services\/(\d+)\/certificate(?:\/(reissue|download))?$/)
  if (certificateMatch) {
    const serviceId = Number(certificateMatch[1])
    const action = certificateMatch[2]
    if (!services.some((s) => s.id === serviceId)) {
      sendProblem(res, 404, 'SERVICE_NOT_FOUND', 'No such client service.')
      return true
    }
    const current = certificates[serviceId]
    if (!current) {
      sendProblem(res, 409, 'SERVICE_NOT_CERTIFICATE', 'This service is not a certificate.')
      return true
    }
    if (isGet && !action) {
      send(res, 200, current)
      return true
    }
    if (isGet && action === 'download') {
      if (current.status !== 'Issued') {
        sendProblem(res, 409, 'CERTIFICATE_NOT_ISSUED', 'The certificate is not issued yet.')
        return true
      }
      send(res, 200, CERTIFICATE_FILES)
      return true
    }
    if (method === 'POST' && (!action || action === 'reissue')) {
      const wanted = action === 'reissue' ? 'Issued' : 'AwaitingConfiguration'
      if (current.status !== wanted) {
        sendProblem(res, 409, 'CERTIFICATE_ORDER_STATE_INVALID', 'The certificate cannot be ordered in its current state.')
        return true
      }
      if (String(body?.csrPem ?? '').includes('PRIVATE KEY')) {
        sendProblem(res, 400, 'CERTIFICATE_PRIVATE_KEY_REFUSED', 'Never send a private key. Send only the certificate signing request.')
        return true
      }
      if (!String(body?.csrPem ?? '').includes('CERTIFICATE REQUEST')) {
        sendProblem(res, 400, 'CERTIFICATE_CSR_INVALID', 'The certificate signing request is not valid.')
        return true
      }
      const sans = Array.isArray(body?.sans) ? body.sans : []
      const names = ['example.com', ...sans]
      certificates[serviceId] = {
        ...current,
        status: 'Validating',
        commonName: 'example.com',
        sans,
        dcvMethod: body.dcvMethod,
        approverEmail: body.approverEmail ?? null,
        organizationName: body.organization?.organizationName ?? null,
        hasCertificate: false,
        validationSteps: names.map((name) => ({
          name,
          method: body.dcvMethod,
          status: 'Pending',
          approverEmail: body.dcvMethod === 'Email' ? body.approverEmail ?? null : null,
          httpUrl: body.dcvMethod === 'Http' ? `http://${name}/.well-known/pki-validation/e2e.txt` : null,
          httpContent: body.dcvMethod === 'Http' ? 'e2e-validation-token' : null,
          cnameHost: body.dcvMethod === 'Cname' ? `_e2e.${name}` : null,
          cnameTarget: body.dcvMethod === 'Cname' ? 'dcv.e2e.test' : null,
          txtRecordName: body.dcvMethod === 'DnsTxt' ? `_dnsauth.${name}` : null,
          txtRecordValue: body.dcvMethod === 'DnsTxt' ? 'e2e-txt-token' : null,
        })),
      }
      send(res, 200, certificates[serviceId])
      return true
    }
  }

  // One service: cancellation state, related invoices, password, cancellation and first-time setup.
  const serviceMatch = path.match(/^\/api\/me\/services\/(\d+)\/(cancellation-status|hosting-info|invoices|change-password|cancel|setup|upgrade-trial)$/)
  if (serviceMatch) {
    const service = services.find((s) => String(s.id) === serviceMatch[1])
    if (!service) {
      sendProblem(res, 404, 'NOT_FOUND', 'Service not found.')
      return true
    }
    if (isGet && serviceMatch[2] === 'cancellation-status') {
      send(res, 200, { pending: false })
      return true
    }
    if (isGet && serviceMatch[2] === 'hosting-info') {
      // The real backend probes the domain over the network; a spec gets the empty reading.
      send(res, 200, { nameservers: [], ssl: null })
      return true
    }
    if (isGet && serviceMatch[2] === 'invoices') {
      send(res, 200, { invoices: [SERVICE_INVOICE], unattributedInvoiceCount: 0 })
      return true
    }
    if (method === 'POST' && serviceMatch[2] === 'upgrade-trial') {
      // Like the real endpoint: the trial ends at once and the service waits for its first payment.
      Object.assign(service, { trialStatus: 'AwaitingPayment', trialDaysLeft: null })
      send(res, 204)
      return true
    }
    if (method === 'POST' && serviceMatch[2] === 'cancel') {
      // Like the real endpoint: an immediate cancellation ends the service before it answers.
      if (body?.type === 'Immediate') {
        service.status = 'Terminated'
      }
      send(res, 204)
      return true
    }
    if (method === 'POST' && serviceMatch[2] === 'setup') {
      // The typed domain is deliberately not stored: a service with a domain makes the
      // backend probe it over the network, which a spec must not depend on.
      service.username = String(body?.username ?? '')
      service.status = 'Active'
      send(res, 204)
      return true
    }
    if (method === 'POST') {
      send(res, 204)
      return true
    }
  }

  // One domain: detail, the three switches, nameservers, the authorisation code and the renewal order.
  if (method === 'POST' && path === '/api/me/domains/transfer-order') {
    send(res, 200, DOMAIN_ORDER)
    return true
  }
  const domainMatch = path.match(/^\/api\/me\/domains\/(\d+)(?:\/(auto-renew|whois-privacy|whois|contact|lock|nameservers|epp|renew))?$/)
  if (domainMatch) {
    if (String(domainState.id) !== domainMatch[1]) {
      sendProblem(res, 404, 'NOT_FOUND', 'Domain not found.')
      return true
    }
    const part = domainMatch[2]
    const switches = { 'auto-renew': 'autoRenew', 'whois-privacy': 'whoisPrivacy', lock: 'isLocked' }
    if (isGet && !part) {
      send(res, 200, domainView())
      return true
    }
    if (method === 'PUT' && part && switches[part]) {
      domainState = { ...domainState, [switches[part]]: Boolean(body?.enabled) }
      send(res, 204)
      return true
    }
    if (isGet && part === 'whois') {
      send(res, 200, WHOIS_RECORD)
      return true
    }
    if (isGet && part === 'contact') {
      send(res, 200, REGISTRANT_CONTACT)
      return true
    }
    if (method === 'PUT' && part === 'whois') {
      send(res, 204)
      return true
    }
    if (method === 'PUT' && part === 'nameservers') {
      nameservers = (body?.nameservers ?? []).map((host, index) => ({ id: index + 1, host: String(host) }))
      send(res, 204)
      return true
    }
    if (method === 'POST' && part === 'epp') {
      send(res, 200, { eppCode: EPP_CODE })
      return true
    }
    if (method === 'POST' && part === 'renew') {
      send(res, 200, DOMAIN_ORDER)
      return true
    }
  }

  // Contacts of the account, kept in memory so an add, an edit and a removal show on the next read.
  if (isGet && path === '/api/clients/me/contacts') {
    send(res, 200, contacts)
    return true
  }
  if (method === 'POST' && path === '/api/clients/me/contacts') {
    lastContactId += 1
    contacts.push({ ...SEEDED_CONTACT, ...body, id: lastContactId })
    send(res, 204)
    return true
  }
  const contactMatch = path.match(/^\/api\/clients\/me\/contacts\/(\d+)$/)
  if (contactMatch && (method === 'PUT' || method === 'DELETE')) {
    const contact = contacts.find((c) => String(c.id) === contactMatch[1])
    if (!contact) {
      sendProblem(res, 404, 'NOT_FOUND', 'Contact not found.')
      return true
    }
    if (method === 'PUT') {
      Object.assign(contact, body)
    } else {
      contacts = contacts.filter((c) => String(c.id) !== contactMatch[1])
    }
    send(res, 204)
    return true
  }

  // The team: list, invite (accepted, not listed until the invitee accepts), remove.
  if (isGet && path === '/api/me/users') {
    send(res, 200, team)
    return true
  }
  if (isGet && path === '/api/me/users/invitations') {
    send(res, 200, [])
    return true
  }
  if (method === 'POST' && path === '/api/me/users/invite') {
    send(res, 204)
    return true
  }
  const userMatch = path.match(/^\/api\/me\/users\/([^/]+)$/)
  if (method === 'DELETE' && userMatch) {
    team = team.filter((member) => member.userId !== userMatch[1])
    send(res, 204)
    return true
  }

  // Mail history of the account: empty, one page of the hundred rows the BFF always asks for.
  if (isGet && path === '/api/me/emails') {
    send(res, 200, firstPage([], 100))
    return true
  }

  // Saved payment methods: list, open a save session (a redirect to the gateway), complete it on return,
  // make one the default and withdraw the consent.
  if (isGet && path === '/api/me/stored-payment-methods') {
    send(res, 200, storedMethods)
    return true
  }
  if (method === 'POST' && path === '/api/me/stored-payment-methods/sessions') {
    // As the real validator: the wording version is required and at most 50 characters (CardChargeConsent.MaxTextVersionLength).
    const version = body?.consentTextVersion
    if (typeof version !== 'string' || version.trim() === '' || version.length > 50) {
      sendProblem(res, 400, 'VALIDATION_ERROR', 'Validation failed.', { consentTextVersion: ['The consent text version is required.'] })
      return true
    }
    send(res, 200, { sessionId: STORED_SESSION_ID, mode: 'Redirect', clientToken: null, redirectUrl: GATEWAY_PAGE_URL })
    return true
  }
  const completeMatch = path.match(/^\/api\/me\/stored-payment-methods\/sessions\/([^/]+)\/complete$/)
  if (method === 'POST' && completeMatch) {
    if (completeMatch[1] !== STORED_SESSION_ID) {
      sendProblem(res, 404, 'NOT_FOUND', 'No such save session.')
      return true
    }
    if (!storedMethods.some((m) => m.consentId === STORED_CARD_NEW.consentId)) {
      storedMethods = [...storedMethods, { ...STORED_CARD_NEW }]
    }
    send(res, 200, STORED_CARD_NEW)
    return true
  }
  const defaultMatch = path.match(/^\/api\/me\/stored-payment-methods\/consents\/(\d+)\/default$/)
  if (method === 'POST' && defaultMatch) {
    storedMethods = storedMethods.map((m) => ({ ...m, isDefault: String(m.consentId) === defaultMatch[1] }))
    send(res, 204)
    return true
  }
  const consentMatch = path.match(/^\/api\/me\/stored-payment-methods\/consents\/(\d+)$/)
  if (method === 'DELETE' && consentMatch) {
    storedMethods = storedMethods.filter((m) => String(m.consentId) !== consentMatch[1])
    send(res, 204)
    return true
  }

  // Two-factor: enrolment, then the flag on the profile follows the accepted code.
  if (method === 'POST' && path === '/api/me/2fa/setup') {
    send(res, 200, { secret: TWO_FACTOR.secret, qrCodeUri: TWO_FACTOR.qrCodeUri })
    return true
  }
  if (method === 'POST' && (path === '/api/me/2fa/enable' || path === '/api/me/2fa/disable')) {
    profile = { ...profile, twoFactorEnabled: path.endsWith('/enable') }
    send(res, 204)
    return true
  }

  return false
}

/**
 * Answers a scripted route, when a spec scripted one.
 *
 * @param {string} method HTTP method.
 * @param {string} path Request path without the query string.
 * @param {import('node:http').ServerResponse} res The response to write.
 * @returns {boolean} True when a scripted answer was written.
 */
const answerScripted = (method, path, res) => {
  const answer = scripted.get(`${method} ${path}`)
  if (!answer) {
    return false
  }
  sendProblem(res, answer.status, answer.code ?? 'SCRIPTED', answer.detail ?? 'Scripted failure.', answer.errors)
  return true
}

const server = createServer(async (req, res) => {
  const url = new URL(req.url ?? '/', 'http://stub.local')
  const method = req.method ?? 'GET'
  const path = url.pathname

  // Test-only control endpoints; never logged themselves.
  if (path === '/__e2e/frame') {
    res.writeHead(200, { 'Content-Type': 'text/html' })
    res.end(`<!doctype html><title>Framed</title><p>A framed site</p>
<h1 data-testid="site-title">Title</h1>
<button data-testid="forge-bad-id">bad id</button><button data-testid="forge-bad-version">bad version</button><button data-testid="forge-unknown">unknown</button>
<script>
const say = (extra) => parent.postMessage({ type: 'hostpanel.preview.selection', version: 1, release: 'r4', ...extra }, '*')
say({ event: 'ready' })
const on = (id, extra) => document.querySelector('[data-testid="' + id + '"]').addEventListener('click', () => say(extra))
document.addEventListener('keydown', (event) => { if (event.key === 'Escape') { say({ event: 'exit' }) } })
on('site-title', { event: 'toggle', id: 'pages.0.title' })
on('forge-bad-id', { event: 'toggle', id: '<img src=x>' })
on('forge-bad-version', { event: 'toggle', id: 'pages.0.title', version: 2 })
on('forge-unknown', { event: 'toggle', id: 'pages.9.title' })
</script>`)
    return
  }
  if (path === '/__e2e/requests') {
    send(res, 200, received)
    return
  }
  if (path === '/__e2e/reset') {
    received.length = 0
    scripted.clear()
    settingOverrides.clear()
    demoEnabled = false
    hostedGatewayEnabled = false
    plainGatewayEnabled = false
    bankTransferEnabled = true
    bankTransferDetailsEmpty = false
    bankTransferChosen = false
    creditBalance = CREDIT.balance
    invoiceCredit = 0
    storedMethods = seedStoredMethods()
    slidesEnabled = false
    pluginSlots = {}
    account = { ...ACCOUNT }
    emailVerified = true
    tickets = seedTickets()
    profile = { ...CLIENT }
    services = seedServices()
    certificates = seedCertificates()
    domainState = { ...DOMAIN }
    nameservers = seedNameservers()
    contacts = [{ ...SEEDED_CONTACT }]
    team = [{ ...TEAM_OWNER }, { ...TEAM_MEMBER }]
    sshKeys = []
    virtualServerState = 'Running'
    pluginSiteStatus = PLUGIN_SITE.status
    pluginVersions = { stage: 14, live: 13 }
    lastSshKey = 0
    lastContactId = Number(SEEDED_CONTACT.id)
    send(res, 204)
    return
  }
  if (path === '/__e2e/email-verified') {
    const state = await readJson(req)
    emailVerified = Boolean(state.verified)
    send(res, 204)
    return
  }
  if (path === '/__e2e/settings') {
    const setting = await readJson(req)
    settingOverrides.set(String(setting.key), String(setting.value))
    send(res, 204)
    return
  }
  if (path === '/__e2e/account') {
    account = { ...ACCOUNT, ...(await readJson(req)) }
    send(res, 204)
    return
  }
  if (path === '/__e2e/demo') {
    const demo = await readJson(req)
    demoEnabled = demo.enabled === true
    send(res, 204)
    return
  }
  if (path === '/__e2e/gateways') {
    const gateways = await readJson(req)
    hostedGatewayEnabled = gateways.hosted === true
    plainGatewayEnabled = gateways.plain === true
    bankTransferEnabled = gateways.bankTransfer !== false
    bankTransferDetailsEmpty = gateways.bankTransferDetailsEmpty === true
    send(res, 204)
    return
  }
  if (path === '/__e2e/plugin-stage') {
    // Moves the staged version on, as another tab or a finishing deployment would.
    pluginVersions.stage = (await readJson(req)).version
    send(res, 204)
    return
  }
  if (path === '/__e2e/plugin-slots') {
    pluginSlots = await readJson(req)
    send(res, 204)
    return
  }
  if (path === '/__e2e/slides') {
    const slides = await readJson(req)
    slidesEnabled = slides.enabled === true
    send(res, 204)
    return
  }
  if (path === '/__e2e/script') {
    const answer = await readJson(req)
    scripted.set(`${answer.method} ${answer.path}`, answer)
    send(res, 204)
    return
  }

  const body = method === 'GET' ? null : await readJson(req)
  received.push({ method, path, query: url.search, body, language: String(req.headers['x-language'] ?? '') })

  if (answerScripted(method, path, res)) {
    return
  }
  if (!route(method, path, body, res, url.searchParams, String(req.headers['x-language'] ?? 'en'))) {
    sendProblem(res, 404, 'NOT_FOUND', `No e2e fixture for ${method} ${path}.`)
  }
})

server.listen(STUB_PORT, '127.0.0.1', () => {
  process.stdout.write(`e2e stub backend listening on ${STUB_PORT}\n`)
})
