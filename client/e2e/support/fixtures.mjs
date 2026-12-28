/**
 * Fixtures shared by the e2e stub backend (`stub-backend.mjs`) and the specs.
 *
 * One module on purpose: a spec asserts on the very strings the stub serves, so the two can
 * never drift apart. Plain `.mjs` because the stub is started by Playwright's `webServer` with
 * `node` directly, with no TypeScript loader in between.
 *
 * Shapes follow what the C# backend sends (camelCase `ProductDto`, `InvoiceDto` and the rest); the Nuxt
 * BFF in `server/api/portal/**` maps them exactly as it does in production.
 *
 * @module e2e/support/fixtures
 */

/** Port the stub backend listens on; the Nuxt server is pointed at it through `API_URL`. */
export const STUB_PORT = Number(process.env.E2E_STUB_PORT || 5999)

/** Base URL of the stub backend, used by specs to read what it received. */
export const STUB_URL = `http://127.0.0.1:${STUB_PORT}`

/** Access token the stub hands out on sign-in; the stub accepts any bearer, so this only needs to be non-empty. */
export const ACCESS_TOKEN = 'e2e-access-token'

/** Password the stub refuses, to exercise the sign-in failure path. */
export const WRONG_PASSWORD = 'wrong-password'

/** The hosting plan the plan-to-cart flow buys. */
export const PLAN = {
  id: 11,
  groupId: 1,
  name: 'E2E Starter',
  description: 'Starter hosting for the end-to-end suite',
  status: 'Active',
  pricing: { monthly: 5, annual: 48 },
  prices: [
    { currencyCode: 'USD', monthly: 5, annual: 48 },
    { currencyCode: 'AMD', monthly: 2000, annual: 19200 },
  ],
}

/** A second, dearer plan so the pricing page has more than one card to choose between. */
export const PLAN_PRO = {
  id: 12,
  groupId: 1,
  name: 'E2E Business',
  description: 'Business hosting for the end-to-end suite',
  status: 'Active',
  pricing: { monthly: 15, annual: 144 },
  // The operator's recommended plan, so the pricing pages draw their badge.
  isFeatured: true,
  // The one plan that can be tried for free.
  trialEnabled: true,
  trialDays: 14,
  prices: [
    { currencyCode: 'USD', monthly: 15, annual: 144 },
    { currencyCode: 'AMD', monthly: 6000, annual: 57600 },
  ],
}

/**
 * The product a domain order hangs on. The backend finds it by its product type
 * (`GET /api/public/products/domain`) and the storefront adds a domain to the cart only when it
 * exists; it sits in a group of its own so no hosting page lists it.
 */
export const DOMAIN_PRODUCT = {
  id: 90,
  groupId: 9,
  name: 'E2E Domain Registration',
  type: 'Domain',
  description: 'The product domain orders are placed on',
  status: 'Active',
  pricing: { monthly: 0, annual: 0 },
  prices: [
    { currencyCode: 'USD', monthly: 0, annual: 0 },
    { currencyCode: 'AMD', monthly: 0, annual: 0 },
  ],
}

/**
 * Builds one catalogue plan of an extra family group, so the home page has more families than it
 * shows.
 *
 * @param {number} id Product id.
 * @param {number} groupId Group the plan belongs to.
 * @param {string} name Plan name.
 * @param {number} monthly Monthly price in USD.
 * @param {string} type Product type the catalogue reports.
 * @returns {{ id: number, groupId: number, name: string, description: string, status: string, type: string, pricing: { monthly: number, annual: number }, prices: { currencyCode: string, monthly: number, annual: number }[] }} The plan, priced in USD and AMD.
 */
const familyPlan = (id, groupId, name, monthly, type) => ({
  id,
  groupId,
  name,
  description: `${name} plan for the end-to-end suite`,
  status: 'Active',
  type,
  pricing: { monthly, annual: monthly * 10 },
  prices: [
    { currencyCode: 'USD', monthly, annual: monthly * 10 },
    { currencyCode: 'AMD', monthly: monthly * 400, annual: monthly * 4000 },
  ],
})

/** The mailbox plan, a component of {@link BUNDLE}. */
export const MAILBOX_PLAN = familyPlan(41, 4, 'E2E Mailbox', 3, 'Email')

/** Plans of the extra families: five VPS plans (an odd count, to test the centred last row), then one each for dedicated servers, email and SSL. */
export const EXTRA_FAMILY_PLANS = [
  familyPlan(21, 2, 'E2E VPS Small', 9, 'Vps'),
  familyPlan(22, 2, 'E2E VPS Medium', 18, 'Vps'),
  familyPlan(23, 2, 'E2E VPS Large', 36, 'Vps'),
  familyPlan(24, 2, 'E2E VPS Pro', 72, 'Vps'),
  familyPlan(25, 2, 'E2E VPS Max', 144, 'Vps'),
  familyPlan(31, 3, 'E2E Dedicated One', 80, 'Dedicated'),
  MAILBOX_PLAN,
  familyPlan(51, 5, 'E2E SSL Basic', 12, 'Ssl'),
]

/**
 * The product bundle `GET /api/public/product-bundles` serves: hosting (the primary component) and a
 * mailbox, a domain for one year and ten percent off.
 */
export const BUNDLE = {
  id: 5,
  name: 'E2E Launch Pack',
  description: 'Hosting, a mailbox and a domain for the end-to-end suite',
  includesDomain: true,
  domainYears: 1,
  discountType: 'Percentage',
  discountAmount: 10,
  discountCurrency: null,
  components: [
    { productId: PLAN.id, name: PLAN.name, isPrimary: true },
    { productId: MAILBOX_PLAN.id, name: MAILBOX_PLAN.name, isPrimary: false },
  ],
}

/** Every product the catalogue endpoint serves. */
export const PRODUCTS = [PLAN, PLAN_PRO, DOMAIN_PRODUCT, ...EXTRA_FAMILY_PLANS]

/** The hosting product group, the family the product page is headed by. */
export const HOSTING_GROUP = { id: 1, name: 'Web Hosting', description: null, productCount: 2 }

/**
 * The catalogue's product groups as `GET /api/public/product-groups` serves them: active groups only,
 * with no staff field. The hosting group is a product family; the domain product's group (9) is
 * switched off, so the endpoint leaves it out and no family page lists the domain product.
 */
export const PRODUCT_GROUPS = [
  HOSTING_GROUP,
  { id: 2, name: 'VPS Hosting', description: 'Virtual servers with root access for the end-to-end suite', productCount: 5 },
  { id: 3, name: 'Dedicated Servers', description: null, productCount: 1 },
  { id: 4, name: 'Business Email', description: null, productCount: 1 },
  { id: 5, name: 'SSL Certificates', description: null, productCount: 1 },
]

/**
 * The specification lines of the hosting group, as `GET /api/product-features` serves them: the
 * same labels for both plans, so the plan comparison has rows to show.
 */
export const HOSTING_SPECIFICATIONS = [
  { id: 1, productId: PLAN.id, label: 'Disk space', value: '10 GB', sortOrder: 1 },
  { id: 2, productId: PLAN_PRO.id, label: 'Disk space', value: '50 GB', sortOrder: 1 },
  { id: 3, productId: PLAN.id, label: 'Websites', value: '1', sortOrder: 2 },
  { id: 4, productId: PLAN_PRO.id, label: 'Websites', value: '10', sortOrder: 2 },
  { id: 5, productId: PLAN.id, label: 'Free SSL', value: 'Yes', sortOrder: 3 },
  { id: 6, productId: PLAN_PRO.id, label: 'Free SSL', value: 'Yes', sortOrder: 3 },
]

/** The enabled billing currencies: USD is the base one, so a guest is priced in it until they pick AMD. */
export const CURRENCIES = [
  { code: 'USD', numeric: '840', prefix: '$', suffix: '', decimals: 2, isBase: true },
  { code: 'AMD', numeric: '051', prefix: '', suffix: ' AMD', decimals: 0, isBase: false },
]

/**
 * The catalogue as `GET /api/public/products?currency=` prices it: every product's `pricing` is its stored
 * price in the requested currency (the base one when the code is missing or unknown).
 *
 * @param {string | null} code Requested ISO 4217 code, or null for the payer's default.
 * @returns {object[]} The products, priced in that currency.
 */
export const productsIn = (code) =>
  PRODUCTS.map((product) => {
    const price = product.prices.find((p) => p.currencyCode === code) ?? product.prices[0]
    return { ...product, pricing: { monthly: price.monthly, annual: price.annual } }
  })

/** Domain that the stub reports as already registered. */
export const TAKEN_DOMAIN = 'taken-e2e.com'

/** Search term whose `.com` result is available (the stub answers "available" for every name but {@link TAKEN_DOMAIN}). */
export const FREE_TERM = 'fresh-e2e'

/** TLD price table served by `GET /api/domains/tld-pricing`. */
export const TLD_PRICING = {
  currency: { code: 'USD', prefix: '$' },
  pricing: [
    {
      tld: 'com',
      sellCurrency: 'USD',
      register: [{ years: 1, amount: 10 }],
      transfer: [{ years: 1, amount: 10 }],
      renew: [{ years: 1, amount: 12 }],
      categories: ['popular'],
    },
    {
      tld: 'net',
      sellCurrency: 'USD',
      register: [{ years: 1, amount: 12 }],
      transfer: [{ years: 1, amount: 12 }],
      renew: [{ years: 1, amount: 14 }],
      categories: ['popular'],
    },
  ],
}

/** TLD price table priced in AMD, served when `GET /api/domains/tld-pricing?currency=AMD` is asked. */
export const TLD_PRICING_AMD = {
  currency: { code: 'AMD', prefix: '' },
  pricing: [
    { ...TLD_PRICING.pricing[0], sellCurrency: 'AMD', register: [{ years: 1, amount: 4000 }], transfer: [{ years: 1, amount: 4000 }], renew: [{ years: 1, amount: 4800 }] },
    { ...TLD_PRICING.pricing[1], sellCurrency: 'AMD', register: [{ years: 1, amount: 4800 }], transfer: [{ years: 1, amount: 4800 }], renew: [{ years: 1, amount: 5600 }] },
  ],
}

/** The signed-in customer, as `GET /api/clients/me` returns them. */
export const CLIENT = {
  id: 1,
  firstName: 'Eve',
  lastName: 'Tester',
  companyName: null,
  email: 'e2e@example.com',
  phone: null,
  address: { street: null, address2: null, city: null, state: null, postCode: null, country: 'US' },
  language: null,
  currency: 'USD',
  paymentMethod: 'bank_transfer',
  notifications: {
    general: true,
    invoice: true,
    support: true,
    product: true,
    domain: true,
    affiliate: false,
    marketingOptIn: false,
    statusUpdate: false,
  },
  twoFactorEnabled: false,
  contacts: [],
}

/** Credentials the stub accepts on sign-in. */
export const CLIENT_CREDENTIALS = { email: CLIENT.email, password: 'correct-horse' }

/**
 * A second customer whose account has two-factor on: the stub answers their password step with a
 * challenge instead of a session, and finishes it on {@link TWO_FACTOR_LOGIN_CODE}.
 */
export const TWO_FACTOR_CREDENTIALS = { email: 'two-factor@example.com', password: 'correct-horse' }

/** The challenge token the stub hands out with the two-factor sign-in step. */
export const TWO_FACTOR_PENDING_TOKEN = 'e2e-pending-token'

/** The only code the stub accepts on the second sign-in step. */
export const TWO_FACTOR_LOGIN_CODE = '654321'

/** The unpaid invoice the pay flow settles. */
export const INVOICE = {
  id: 501,
  status: 'Unpaid',
  currency: 'USD',
  invoiceDate: '2030-01-01T00:00:00Z',
  dueDate: '2030-01-15T00:00:00Z',
  createdAt: '2030-01-01T00:00:00Z',
  paidAt: null,
  total: 5,
  amountDue: 5,
  subTotal: 5,
  tax: 0,
  taxRate: 0,
  credit: 0,
  isCreditTopUp: false,
  isBankTransferPending: false,
  paymentMethod: null,
  items: [{ id: 1, description: 'E2E Starter - monthly', unitPrice: 5, quantity: 1, amount: 5 }],
  transactions: [],
}

/** The id of the top-up invoice the stub raises when the client adds funds. */
export const TOP_UP_INVOICE_ID = 777

/** The credit the signed-in client starts with: a balance, the limits of one top-up and one history line. */
export const CREDIT = {
  balance: 20,
  currency: 'USD',
  topUpMinimum: 5,
  topUpMaximum: 100,
  entries: {
    items: [{ id: 31, date: '2030-01-02T09:00:00Z', movement: 'AdminAdd', change: 20, balanceAfter: 20, invoiceId: null }],
    pageNumber: 1,
    pageSize: 10,
    totalCount: 1,
    totalPages: 1,
  },
}

/** The credit notes issued to the signed-in client: an applied account credit note and a voided one, newest first. */
export const CREDIT_NOTES = [
  {
    id: 41,
    number: 'CN-0041',
    status: 'Applied',
    method: 'AccountCredit',
    invoiceId: 12,
    currency: 'USD',
    subTotal: 50,
    taxRate: 20,
    tax: 10,
    total: 60,
    reason: 'Service was down for two days',
    issuedAt: '2030-01-03T09:00:00Z',
    voidedAt: null,
  },
  {
    id: 40,
    number: 'CN-0040',
    status: 'Voided',
    method: 'GatewayRefund',
    invoiceId: 11,
    currency: 'USD',
    subTotal: 10,
    taxRate: 0,
    tax: 0,
    total: 10,
    reason: 'Issued by mistake',
    issuedAt: '2030-01-01T09:00:00Z',
    voidedAt: '2030-01-02T09:00:00Z',
  },
]

/** Operator settings the storefront reads; a light default and an uploaded light/dark logo pair. */
export const PUBLIC_SETTINGS = [
  { key: 'portal.template', value: 'aurora' },
  { key: 'portal.theme.default', value: 'light' },
  { key: 'portal.theme.user_toggle', value: 'true' },
  { key: 'portal.logo', value: '/logo.svg' },
  { key: 'portal.logo.dark', value: '/logo-dark.svg' },
  // Every home section on and every figure, switch and response time set, as the demo seed does.
  { key: 'portal.sections.stats', value: 'true' },
  { key: 'portal.sections.partners', value: 'true' },
  { key: 'portal.sections.services', value: 'true' },
  { key: 'portal.sections.process', value: 'true' },
  { key: 'portal.sections.plans', value: 'true' },
  { key: 'portal.sections.comparison', value: 'true' },
  { key: 'portal.sections.dashboard', value: 'true' },
  { key: 'portal.sections.use_cases', value: 'true' },
  { key: 'portal.sections.migration', value: 'true' },
  { key: 'portal.sections.projects', value: 'true' },
  { key: 'portal.sections.testimonials', value: 'true' },
  { key: 'portal.sections.faq', value: 'true' },
  { key: 'portal.sections.cta', value: 'true' },
  { key: 'portal.sections.locations', value: 'true' },
  { key: 'portal.sections.performance', value: 'true' },
  { key: 'portal.sections.security', value: 'true' },
  { key: 'portal.sections.apps', value: 'true' },
  { key: 'portal.sections.guarantees', value: 'true' },
  { key: 'portal.sections.support', value: 'true' },
  { key: 'portal.sections.trusted', value: 'true' },
  { key: 'portal.stats.response_time', value: '180 ms' },
  { key: 'portal.stats.sites_hosted', value: '12,000+' },
  { key: 'portal.stats.support_response', value: '15 min' },
  { key: 'portal.stats.uptime', value: '99.9%' },
  { key: 'portal.features.ssl', value: 'true' },
  { key: 'portal.features.ddos', value: 'true' },
  { key: 'portal.features.backups', value: 'true' },
  { key: 'portal.features.malware', value: 'true' },
  { key: 'portal.features.firewall', value: 'true' },
  { key: 'portal.installer.app_count', value: '150+' },
  { key: 'portal.guarantee.money_back_days', value: '30' },
  { key: 'portal.guarantee.no_hidden_fees', value: 'true' },
  { key: 'portal.migration.free', value: 'true' },
  { key: 'portal.support.response.chat', value: '1 min' },
  { key: 'portal.support.response.ticket', value: '1 hour' },
  { key: 'portal.support.response.email', value: '4 hours' },
  { key: 'portal.support.response.phone', value: '5 min' },
]

/** What the contact form submits, reused by the spec to fill the form and to check what arrived. */
export const CONTACT = {
  name: 'Eve Tester',
  email: 'e2e@example.com',
  message: 'Hello from the end-to-end suite.',
}

/** Two published knowledge-base articles; the first carries markup the page must neutralise. */
export const KB_ARTICLES = [
  {
    id: 31,
    title: 'How to reset your password',
    content: '<p>Open <strong>account settings</strong> and choose a new password.</p>'
      + '<script>window.__kbXss = 1</script>'
      + '<img src="x" onerror="window.__kbXss = 2">'
      + '<a href="javascript:window.__kbXss = 3">bad link</a>',
    category: 'Account',
    isPublished: true,
  },
  {
    id: 32,
    title: 'Update your billing details',
    content: '<p>Billing details live under the account page.</p>',
    category: 'Billing',
    isPublished: true,
  },
]

/** One published announcement whose body also carries a script, to prove it is stripped. */
export const ANNOUNCEMENT = {
  id: 7,
  title: 'Scheduled maintenance window',
  content: '<p>We will <em>upgrade</em> the platform on Sunday.</p><script>window.__newsXss = 1</script>',
  publishedAt: '2030-03-05T09:00:00Z',
}

/** Support departments a new ticket can be routed to. */
export const DEPARTMENTS = [
  { id: 1, name: 'Technical Support' },
  { id: 2, name: 'Sales' },
]

/** What the new-ticket spec types. */
export const NEW_TICKET = {
  subject: 'E2E: my site is slow',
  message: 'The homepage takes ten seconds to load.',
}

/** Reply the ticket spec posts onto an open ticket. */
export const TICKET_REPLY = 'Thanks, this is still happening.'

/** The open ticket the stub starts with (restored on every reset), as the list endpoint returns it (`MyTicketListItemDto`). */
export const SEEDED_TICKET = {
  id: 801,
  subject: 'Seeded e2e ticket',
  status: 'Open',
  priority: 'Medium',
  createdAt: '2030-02-01T10:00:00Z',
  replyCount: 1,
  departmentName: 'Technical Support',
  lastReplyAt: '2030-02-01T11:00:00Z',
}

/** The opening message and the staff answer of {@link SEEDED_TICKET} (`TicketDto.Message` and `TicketReplyDto`). */
export const SEEDED_TICKET_THREAD = {
  message: 'Seeded opening message.',
  replies: [
    { id: 1, message: 'Seeded staff answer.', authorName: 'Support Agent', isStaffReply: true, createdAt: '2030-02-01T11:00:00Z' },
  ],
}

/** A hosting service that is already set up (it has a control-panel user). */
export const SERVICE = {
  id: 21,
  productId: PLAN.id,
  productName: PLAN.name,
  billingCycle: 'monthly',
  status: 'Active',
  nextRenewalAt: '2030-02-01T00:00:00Z',
  domain: 'e2e-site.com',
  username: 'e2euser',
  price: 5,
  firstPaymentAmount: 5,
  paymentMethod: null,
  server: null,
  createdAt: '2030-01-01T00:00:00Z',
  suspensionSource: null,
  usage: null,
}

/** A registered domain, as `GET /api/me/domains` returns it. */
export const DOMAIN = {
  id: 41,
  name: 'e2e-site.com',
  status: 'Active',
  registeredAt: '2029-02-01T00:00:00Z',
  expiresAt: '2030-02-01T00:00:00Z',
  autoRenew: true,
  whoisPrivacy: false,
  isLocked: true,
  firstPaymentAmount: 10,
  recurringAmount: 12,
  paymentMethod: null,
  priceCurrency: 'USD',
  nextDueDate: '2030-02-01T00:00:00Z',
  registrationPeriod: 1,
  management: { dnsManagement: false, emailForwarding: false, nameservers: [], dnsRecords: [], emailForwardingRules: [] },
}

/** Invoice ids the stub treats as the three hosted-gateway outcomes (any other id is unknown to it). */
export const GATEWAY_PAID_INVOICE = '501'

/** The invoice id whose hosted-gateway payment is still being confirmed. */
export const GATEWAY_PENDING_INVOICE = '502'

/** The invoice id whose hosted-gateway payment was declined. */
export const GATEWAY_DECLINED_INVOICE = '503'

/** Email the register spec uses to make the stub refuse the form with a field error. */
export const TAKEN_EMAIL = 'taken@e2e.test'

/** The sentence the stub puts on the refused email field (a server sentence the page must show verbatim). */
export const TAKEN_EMAIL_MESSAGE = 'E2E: this email is already registered.'

/** Email the contact spec uses to make the stub refuse the form with a field error. */
export const BAD_CONTACT_EMAIL = 'bad-contact@e2e.test'

/** The sentence the stub puts on the refused contact email field. */
export const BAD_CONTACT_EMAIL_MESSAGE = 'E2E: this email address is not accepted.'

/** A new profile name the account spec saves. */
export const NEW_FIRST_NAME = 'Evelyn'

/** The disk and bandwidth figures the server last reported for {@link SERVICE_MANAGED}, both with a limit so both bars show. */
export const SERVICE_USAGE = {
  diskUsedMb: 512,
  diskLimitMb: 2048,
  bandwidthUsedMb: 1024,
  bandwidthLimitMb: 10240,
  updatedAt: '2030-01-15T00:00:00Z',
}

/**
 * A hosting service that is already set up and has NO domain.
 *
 * The backend resolves the live nameservers and certificate of a service's domain (a DNS lookup
 * and a TLS handshake), which a spec must not depend on the network for. A service without a
 * domain returns an empty answer without looking anything up. Every spec that opens a service's
 * detail page therefore uses this one (or {@link SERVICE_PENDING}), never {@link SERVICE}.
 */
export const SERVICE_MANAGED = {
  id: 22,
  productId: PLAN_PRO.id,
  productName: PLAN_PRO.name,
  billingCycle: 'monthly',
  status: 'Active',
  nextRenewalAt: '2030-02-01T00:00:00Z',
  domain: null,
  username: 'e2emgd',
  price: 15,
  firstPaymentAmount: 15,
  paymentMethod: null,
  server: null,
  createdAt: '2030-01-01T00:00:00Z',
  suspensionSource: null,
  usage: SERVICE_USAGE,
}

/** The id the stub gives the service a started trial creates. */
export const STARTED_TRIAL_ID = 62

/** A set-up service whose free trial is running (no domain, for the reason {@link SERVICE_MANAGED} gives). */
export const SERVICE_TRIAL = {
  ...SERVICE_MANAGED,
  id: 71,
  username: 'e2etrial',
  trialStatus: 'Active',
  trialEndsAt: '2030-01-18T00:00:00Z',
  trialDaysLeft: 3,
}

/** What the stub answers for the managed service's SSH access; the username and command are filled from the service. */
export const SSH_ACCESS = {
  state: 'Available',
  hostname: 'panel.e2e.test',
  port: 2222,
  maxKeys: 20,
}

/** A throwaway ED25519 public key (no private half exists anywhere in the suite). */
export const SSH_PUBLIC_KEY = 'ssh-ed25519 AAAAC3NzaC1lZDI1NTE5AAAAIG6EJIHRxsxge2aZnl+clPBfoX0nmvD7FfHXM2QQ3+3b e2e@laptop'

/** A paid hosting service that has no control-panel account yet, so it needs the setup wizard (no domain, for the same reason as {@link SERVICE_MANAGED}). */
export const SERVICE_PENDING = {
  id: 23,
  productId: PLAN.id,
  productName: PLAN.name,
  billingCycle: 'monthly',
  status: 'Pending',
  nextRenewalAt: '2030-02-01T00:00:00Z',
  domain: null,
  username: null,
  price: 5,
  firstPaymentAmount: 5,
  paymentMethod: null,
  server: null,
  createdAt: '2030-01-01T00:00:00Z',
  suspensionSource: null,
  usage: null,
}

/** A hosting service suspended for an overdue invoice (no domain, for the same reason as {@link SERVICE_MANAGED}). */
export const SERVICE_SUSPENDED = {
  id: 24,
  productId: PLAN.id,
  productName: PLAN.name,
  billingCycle: 'monthly',
  status: 'Suspended',
  nextRenewalAt: '2030-02-01T00:00:00Z',
  domain: null,
  username: 'e2esusp',
  price: 5,
  firstPaymentAmount: 5,
  paymentMethod: null,
  server: null,
  createdAt: '2030-01-01T00:00:00Z',
  suspensionSource: 'Overdue',
  usage: null,
}

/** What the setup wizard types: a valid hostname, a username of 3-8 letters/digits, a password of 8+ characters. */
export const SETUP = {
  domain: 'wizard-e2e.com',
  username: 'wizuser',
  password: 'wizard-pass-1',
}

/** The new control-panel password the service spec sets. */
export const NEW_SERVICE_PASSWORD = 'fresh-pass-123'

/** The reason the cancellation spec gives. */
export const CANCEL_REASON = 'E2E: moving to another plan.'

/** The invoice raised against {@link SERVICE_MANAGED}, as `GET /api/me/services/:id/invoices` lists it. */
export const SERVICE_INVOICE = {
  id: INVOICE.id,
  invoiceDate: INVOICE.invoiceDate,
  dueDate: INVOICE.dueDate,
  total: INVOICE.total,
  status: INVOICE.status,
}

/** The nameservers the domain starts with, as `GET /api/me/domains/:id` carries them in `management.nameservers`. */
export const DOMAIN_NAMESERVERS = [
  { id: 1, host: 'ns1.e2e-site.test' },
  { id: 2, host: 'ns2.e2e-site.test' },
]

/** The custom nameservers the domain spec saves. */
export const NEW_NAMESERVERS = ['ns1.fresh-e2e.test', 'ns2.fresh-e2e.test']

/** The authorisation code the stub issues on request. */
export const EPP_CODE = 'EPP-E2E-CODE'

/** What the domain transfer spec types. */
export const TRANSFER = {
  domain: 'moved-e2e.com',
  eppCode: 'EPP-E2E-1',
}

/** Order the stub answers every order placement with (order, its invoice, the payment token and what it bills). */
export const ORDER = {
  orderId: 301,
  invoiceId: INVOICE.id,
  paymentToken: 'tok-e2e',
  total: PLAN.pricing.monthly,
  currency: 'USD',
}

/**
 * What an order of {@link BUNDLE} bills: hosting $48 + mailbox $30 + domain $10 a year, less the bundle's 10%. The client
 * compares the billed total with the one it showed, so the stub bills the bundle as the backend would.
 */
export const BUNDLE_ORDER_TOTAL = 79.2

/** Id of an order whose hosted-gateway payment the stub reports as declined (the placed order, {@link ORDER}, is the paid one). */
export const ORDER_DECLINED_ID = 302

/** Order raised by a domain renewal or transfer; the invoice is the unpaid one. */
export const DOMAIN_ORDER = {
  orderId: 701,
  invoiceId: INVOICE.id,
}

/** Payment gateways enabled for a new order: bank transfer only, because it needs no card element or bank redirect. */
export const GATEWAY_METHODS = [
  { module: 'bank_transfer', displayName: 'Bank transfer', supportsStoredCredentials: false },
]

/** The bank details and reference the stub answers once the signed-in client has chosen the bank transfer for {@link INVOICE}. */
export const BANK_TRANSFER_DETAILS = {
  invoiceId: 501,
  reference: 'INV-501',
  amountDue: 5,
  currency: 'USD',
  accountName: 'E2E Hosting LLC',
  iban: 'AM00 E2E0 0000 0000',
  swift: 'E2EAAMXX',
  bankName: 'E2E Bank',
  instructions: 'Pay within five days.',
}

/** The details the stub answers when the operator left every bank detail and the instructions empty. */
export const EMPTY_BANK_TRANSFER_DETAILS = {
  ...BANK_TRANSFER_DETAILS,
  accountName: null,
  iban: null,
  swift: null,
  bankName: null,
  instructions: null,
}

/** The hosted card gateway the stub adds to the gateway list once a spec enables it (`POST /__e2e/gateways`). */
export const HOSTED_GATEWAY = { module: 'e2e_card_gateway', displayName: 'E2E Card Gateway', supportsStoredCredentials: true }

/** A second hosted gateway the stub adds on request (`plain: true`): it cannot keep the method it collects, so checkout offers no save box for it. */
export const PLAIN_GATEWAY = { module: 'e2e_plain_gateway', displayName: 'E2E Plain Gateway', supportsStoredCredentials: false }

/** The address the stub sends the payer to for a hosted gateway page; the offline guard blocks the navigation itself, the request is observable. */
export const GATEWAY_PAGE_URL = 'https://gateway.e2e.test/hosted/session'

/** The card the stub holds as already saved, the default one. */
export const STORED_CARD_DEFAULT = {
  consentId: 11, gatewayModuleId: HOSTED_GATEWAY.module, detailsAvailable: true, brand: 'visa', last4: '4242',
  expiryMonth: 9, expiryYear: 2031, isDefault: true,
}

/** A second saved card, not the default. */
export const STORED_CARD_OTHER = {
  consentId: 12, gatewayModuleId: HOSTED_GATEWAY.module, detailsAvailable: true, brand: 'mastercard', last4: '1111',
  expiryMonth: 3, expiryYear: 2032, isDefault: false,
}

/** The session id the stub opens for a save, and the card it adds when that session is completed. */
export const STORED_SESSION_ID = 'e2e-session-1'

/** The card a completed save session adds. */
export const STORED_CARD_NEW = {
  consentId: 13, gatewayModuleId: HOSTED_GATEWAY.module, detailsAvailable: true, brand: 'amex', last4: '0005',
  expiryMonth: 12, expiryYear: 2033, isDefault: false,
}

/** The enrolment the stub answers `POST /api/me/2fa/setup` with. */
export const TWO_FACTOR = {
  secret: 'JBSWY3DPEHPK3PXP',
  qrCodeUri: 'otpauth://totp/E2E:e2e@example.com?secret=JBSWY3DPEHPK3PXP&issuer=E2E',
  code: '123456',
}

/** The sentence the stub puts on a refused two-factor code. */
export const TWO_FACTOR_REFUSED = 'E2E: this code is not valid.'

/*
 * NOTE for the contacts, team and WHOIS fixtures below: they are the backend's own wire shapes
 * (`ContactDto`, `ClientUserDto`, `WhoisDto`, camelCase), which the BFF forwards unmapped, so the
 * client area reads exactly these member names.
 */

/** The contact the account starts with, as `GET /api/clients/me/contacts` lists it (`ContactDto`). */
export const SEEDED_CONTACT = {
  id: 61,
  firstName: 'Carl',
  lastName: 'Contact',
  companyName: null,
  email: 'carl@e2e.test',
  phone: null,
  type: 'General',
  address: { street: null, address2: null, city: null, state: null, postCode: null, country: null },
  notifications: { general: true, invoice: true, support: true, product: true, domain: false, affiliate: false },
}

/** The contact the spec adds. */
export const NEW_CONTACT = {
  firstName: 'Nina',
  lastName: 'Newcontact',
  email: 'nina@e2e.test',
}

/** The first name the contact edit saves. */
export const EDITED_CONTACT_FIRST_NAME = 'Carla'

/**
 * The signed-in person's account, as `GET /api/auth/me` answers (`MyAccountDto`). The portal reads
 * `clientPermissions` from it to decide which sections to show, and `clientId` / `externalAccount`
 * to know whether the person acts for an account at all; the owner of a client record holds every
 * flag, so every section is visible to the flows.
 */
export const ACCOUNT = {
  email: CLIENT.email,
  roles: ['Client'],
  emailVerified: true,
  clientPermissions: 8191,
  clientId: CLIENT.id,
  externalAccount: null,
}

/**
 * `GET /api/auth/me` fields of a member of the account who holds only the read-only email flag: no
 * right to place orders and none to view or pay invoices (`ClientPermission.ViewEmails` is 2048).
 */
export const MEMBER_WITHOUT_PURCHASE_ACCOUNT = {
  clientPermissions: 2048,
}

/**
 * `GET /api/auth/me` fields of a signed-in first-time buyer: no client record and no external
 * account yet (the first order creates the account), so no permission flag is held.
 */
export const FIRST_TIME_BUYER_ACCOUNT = {
  clientPermissions: 0,
  clientId: null,
  externalAccount: null,
}

/** The account owner, listed first in the team and never removable (`ClientUserDto`). */
export const TEAM_OWNER = {
  userId: 'u-owner',
  firstName: 'Eve',
  lastName: 'Tester',
  email: CLIENT.email,
  isOwner: true,
  permissions: 8191,
  lastLoginAt: null,
  createdAt: '2029-01-01T00:00:00Z',
}

/** A team member the owner can remove (`ClientUserDto`). */
export const TEAM_MEMBER = {
  userId: 'u-member',
  firstName: 'Mia',
  lastName: 'Member',
  email: 'member@e2e.test',
  isOwner: false,
  permissions: 8191,
  lastLoginAt: null,
  createdAt: '2029-03-01T00:00:00Z',
}

/** The registry record of {@link DOMAIN}, as `GET /api/me/domains/:id/whois` answers (`WhoisDto`). */
export const WHOIS_RECORD = {
  registrar: 'E2E Registrar Ltd',
  registrant: 'Eve Tester',
  createdAt: '2029-02-01T00:00:00Z',
  expiresAt: '2030-02-01T00:00:00Z',
}

/** The registrant contact of {@link DOMAIN}, as `GET /api/me/domains/:id/contact` answers (`DomainContactDto`). */
export const REGISTRANT_CONTACT = {
  firstName: 'Reggie',
  lastName: 'Registrant',
  organization: null,
  email: 'registrant@e2e.test',
  phone: '+15550100001',
  address1: '1 Registry Street',
  address2: null,
  city: 'Yerevan',
  state: 'Yerevan',
  postalCode: '0001',
  country: 'AM',
}

/** What the invitation form submits. */
export const INVITE = {
  firstName: 'Ivy',
  lastName: 'Invitee',
  email: 'ivy@e2e.test',
}

/** How far ahead the stub reports the next demo reset, in milliseconds (two and a half hours). */
export const DEMO_RESET_IN_MS = 150 * 60 * 1000

/** The demo accounts the stub publishes; the admin one must never reach the customer sign-in page. */
export const DEMO_ACCOUNTS = [
  { role: 'Admin', email: 'admin@demo.test', password: 'demo-admin-pass' },
  { role: 'Client', email: 'client@demo.test', password: 'demo-client-pass' },
]

/** Questions the public FAQ feed serves; the topic is spelled by its enum name, as the API does. */
export const FAQS = [
  { id: 1, category: 'General', question: 'Example question one?', answer: 'Example answer one.', sortOrder: 1 },
  { id: 2, category: 'General', question: 'Example question two?', answer: 'Example answer two.', sortOrder: 2 },
  { id: 3, category: 'Products', question: 'Example question three?', answer: 'Example answer three.', sortOrder: 3 },
]

/** Testimonials the public feed serves. */
export const TESTIMONIALS = [
  { id: 1, name: 'Example Person', company: 'Example Co', role: 'Founder', avatarUrl: null, quote: 'Example quote.', rating: 5, sortOrder: 1 },
]

/** Partners the public feed serves. */
export const PARTNERS = [
  { id: 1, name: 'Example Co', logoUrl: null, url: 'https://example.test', sortOrder: 1 },
  { id: 2, name: 'Alderstone Group', logoUrl: '/demo/partners/alderstone-group.svg', url: null, sortOrder: 2 },
  { id: 3, name: 'Beacon Labs', logoUrl: '/demo/partners/beacon-labs.svg', url: null, sortOrder: 3 },
  { id: 4, name: 'Cobalt Works', logoUrl: '/demo/partners/cobalt-works.svg', url: null, sortOrder: 4 },
  { id: 5, name: 'Delta Studio', logoUrl: '/demo/partners/delta-studio.svg', url: null, sortOrder: 5 },
  { id: 6, name: 'Ember Foods', logoUrl: '/demo/partners/ember-foods.svg', url: null, sortOrder: 6 },
  { id: 7, name: 'Fjord Logistics', logoUrl: '/demo/partners/fjord-logistics.svg', url: null, sortOrder: 7 },
  { id: 8, name: 'Granite Bank', logoUrl: '/demo/partners/granite-bank.svg', url: null, sortOrder: 8 },
]

/** Server locations the public feed serves. */
export const LOCATIONS = [
  { id: 1, countryCode: 'DE', name: 'Example location one', city: 'Example City', latencyNote: '20 ms' },
  { id: 2, countryCode: 'US', name: 'Example location two', city: null, latencyNote: null },
]

/** Projects the public feed serves. */
export const PROJECTS = [
  { id: 1, slug: 'example-project', title: 'Example project', summary: null, description: null, imageUrls: [], url: 'https://example.test', sortOrder: 1 },
  { id: 2, slug: 'northwind-portal', title: 'Northwind Portal', summary: 'A customer portal with online payments.', description: null, imageUrls: ['/demo/projects/northwind-portal.svg'], url: null, sortOrder: 2 },
  { id: 3, slug: 'bluebird-shop', title: 'Bluebird Shop', summary: 'An online store with a fast checkout.', description: null, imageUrls: ['/demo/projects/bluebird-shop.svg'], url: null, sortOrder: 3 },
  { id: 4, slug: 'harborline-tracking', title: 'Harborline Tracking', summary: 'A shipment tracking dashboard.', description: null, imageUrls: ['/demo/projects/harborline-tracking.svg'], url: null, sortOrder: 4 },
]

/**
 * The home-page slides the public feed serves when a spec switches them on: one with an uploaded
 * cover picture and one with none, so the slider is checked on both kinds of cover.
 */
export const SLIDES = [
  {
    id: 1,
    iconName: 'server',
    brandColor: '#2563eb',
    imageUrl: '/demo/slides/cloud-vps.svg',
    productId: null,
    content: { title: 'Example slide with a photograph', tagline: 'Fast hosting', description: 'A slide whose background is an image under a dark scrim.', features: ['Free SSL', 'Daily backups'] },
    links: { demoUrl: null, learnMoreUrl: '/products' },
    callToAction: { text: null, url: null },
    pricing: { monthlyPrice: null, annualPrice: null, fromPrice: null },
  },
  {
    id: 2,
    iconName: 'web',
    brandColor: '#0d9488',
    imageUrl: '',
    productId: null,
    content: { title: 'Example slide without an image', tagline: 'Plain background', description: 'A slide with no image follows the active colour mode.', features: [] },
    links: { demoUrl: null, learnMoreUrl: '/vps' },
    callToAction: { text: null, url: null },
    pricing: { monthlyPrice: null, annualPrice: null, fromPrice: null },
  },
]

/** The id of the fake app plugin the plugin page flow uses. */
export const PLUGIN_ID = 'acme-sites'

/** The fake plugin's one site; its name holds markup, which the page must show as characters. */
export const PLUGIN_SITE = { id: 'blog', name: '<b>Blog</b>', status: 'live' }

/** The one external origin the fake plugin declares; its link must render, any other must not. */
export const PLUGIN_ORIGIN = 'https://sites.example.test'

/** The streamed chat reply, as the fake plugin writes it: one `delta` per piece, with a pause between them. */
export const PLUGIN_CHAT_REPLY = ['Your site ', 'is ', 'live.']

/** How long the fake plugin waits between two chat events, in milliseconds: long enough that a spec sees the reply grow and can press stop (a click waits for the animated button to settle) before the rest arrives. */
export const PLUGIN_CHAT_PAUSE_MS = 600

/**
 * The fake plugin's texts per language: the API resolves every label before a view leaves it, so the stub answers
 * already localised texts in the language of the request's `X-Language`.
 */
export const PLUGIN_TEXTS = {
  en: { menu: 'My sites', sites: 'Sites', site: 'Site', status: 'Status', publish: 'Publish', preview: 'Open preview', elsewhere: 'Elsewhere', name: 'Name', title: 'Site title', save: 'Save', confirm: 'Save the new title for the whole site and everyone who edits it, including the pages that have not been published yet?' },
  ru: { menu: 'Мои сайты', sites: 'Сайты', site: 'Сайт', status: 'Статус', publish: 'Опубликовать', preview: 'Открыть превью', elsewhere: 'В другом месте', name: 'Название', title: 'Заголовок сайта', save: 'Сохранить', confirm: 'Сохранить новый заголовок для всего сайта и для всех, кто его редактирует, включая страницы, которые ещё не опубликованы?' },
  hy: { menu: 'Իմ կայքերը', sites: 'Կայքեր', site: 'Կայք', status: 'Կարգավիճակ', publish: 'Հրապարակել', preview: 'Բացել նախադիտումը', elsewhere: 'Այլ տեղ', name: 'Անվանում', title: 'Կայքի վերնագիր', save: 'Պահպանել', confirm: 'Պահպանե՞լ նոր վերնագիրը ամբողջ կայքի և այն խմբագրող բոլոր մարդկանց համար, ներառյալ դեռ չհրապարակված էջերը:' },
}

/**
 * The plugin index in one language (`PluginUiDto`).
 *
 * @param {keyof typeof PLUGIN_TEXTS} language The request's language.
 * @returns {{ menus: object[], pages: object[] }} The index.
 */
export const pluginUi = (language) => {
  const text = PLUGIN_TEXTS[language] ?? PLUGIN_TEXTS.en
  return {
    menus: [{ pluginId: PLUGIN_ID, id: 'sites-menu', label: text.menu, page: 'sites', icon: 'globe', order: 0 }],
    pages: [
      { pluginId: PLUGIN_ID, id: 'sites', path: '/sites', title: text.sites },
      { pluginId: PLUGIN_ID, id: 'site', path: '/sites/{siteId}', title: text.site },
    ],
  }
}

/**
 * The page view an address names in one language (`PluginPageViewDto`), or null when no page matches.
 *
 * @param {string} address The page address below the plugin's prefix, e.g. `/sites/blog`.
 * @param {keyof typeof PLUGIN_TEXTS} language The request's language.
 * @returns {object | null} The page view.
 */
export const pluginPage = (address, language) => {
  const text = PLUGIN_TEXTS[language] ?? PLUGIN_TEXTS.en
  const segments = address.split('/').filter(Boolean)
  const base = { pluginId: PLUGIN_ID, externalOrigins: [PLUGIN_ORIGIN], iconVersion: '1.0.0' }
  if (segments.length === 1 && segments[0] === 'workspace') {
    return {
      ...base,
      id: 'workspace',
      path: '/workspace',
      title: text.site,
      layout: 'workspace',
      frameOrigins: [PLUGIN_FRAME_ORIGIN],
      view: {
        schema: 1,
        blocks: [{
          kind: 'split',
          panes: [
            { blocks: [{ kind: 'text', text: text.site }, { kind: 'chat', send: { method: 'post', path: '/workspace/chat' }, selection: true }] },
            { blocks: [{ kind: 'preview', id: 'site-preview', sources: [{ id: 'preview', label: text.preview, route: { method: 'get', path: '/workspace/site' }, field: 'previewUrl' }], selection: { sources: ['preview'], route: { method: 'post', path: '/workspace/selection' }, release: { route: { method: 'get', path: '/workspace/site' }, field: 'release' } } }] },
          ],
        }],
      },
    }
  }
  if (segments.length === 1 && segments[0] === 'settings') {
    // A form whose submit asks a question first (#1453): nothing is sent until the reader agrees.
    return {
      ...base,
      id: 'settings',
      path: '/settings',
      title: text.site,
      view: {
        schema: 1,
        blocks: [{
          kind: 'form',
          title: text.title,
          fields: [{ key: 'title', label: text.title, type: 'text' }],
          submit: { route: { method: 'post', path: '/settings' }, label: text.save, confirm: text.confirm },
        }],
      },
    }
  }
  if (segments.length === 1 && segments[0] === 'stage') {
    // A publish button that sends the version on its label (#940): its label and body come from one read of the state.
    return {
      ...base,
      id: 'stage',
      path: '/stage',
      title: text.site,
      view: {
        schema: 1,
        blocks: [
          { id: 'live', kind: 'stat', label: text.status, source: { route: { method: 'get', path: '/stage/state' }, field: 'live' } },
          {
            id: 'publish',
            kind: 'action',
            label: text.publish,
            route: { method: 'post', path: '/stage/publish' },
            refresh: ['live'],
            labelSource: { route: { method: 'get', path: '/stage/state' }, field: 'publishLabel' },
            bodySource: { route: { method: 'get', path: '/stage/state' }, fields: { expectedVersion: 'publishVersion' } },
          },
        ],
      },
    }
  }
  if (segments.length === 1 && segments[0] === 'sites') {
    return {
      ...base,
      id: 'sites',
      path: '/sites',
      title: text.sites,
      view: {
        schema: 1,
        blocks: [
          { kind: 'header', title: text.sites },
          {
            kind: 'table',
            source: { route: { method: 'get', path: '/sites' } },
            columns: [{ field: 'name', label: text.name }, { field: 'status', label: text.status }],
            rowLink: { page: 'site', params: { siteId: 'id' } },
          },
        ],
      },
    }
  }
  if (segments.length === 2 && segments[0] === 'sites') {
    return {
      ...base,
      id: 'site',
      path: '/sites/{siteId}',
      title: text.site,
      view: {
        schema: 1,
        blocks: [
          { kind: 'header', title: text.site },
          { id: 'status', kind: 'stat', label: text.status, source: { route: { method: 'get', path: '/sites/{siteId}' }, field: 'status' } },
          { kind: 'action', label: text.publish, route: { method: 'post', path: '/sites/{siteId}/publish' }, refresh: ['status'] },
          { kind: 'link', label: text.preview, href: `${PLUGIN_ORIGIN}/preview` },
          { kind: 'link', label: text.elsewhere, href: 'https://evil.example.test/' },
          { kind: 'chat', send: { method: 'post', path: '/sites/{siteId}/chat' } },
        ],
      },
    }
  }
  return null
}

/** The stub backend's own origin, which the workspace page's preview frames. */
export const PLUGIN_FRAME_ORIGIN = `http://127.0.0.1:${process.env.E2E_STUB_PORT ?? 5999}`

/** The fake plugin every slot spec uses. */
export const SLOT_PLUGIN_ID = 'acme-sites'

/**
 * The fake widgets' view documents by widget id: `ok` renders text; `broken` is a tabs block with no
 * tab list, which throws while it is set up, so the slot must isolate it; `backups` is a provisioning plugin's service tab, a stat
 * that reads the plugin's own route for the service on screen; `slow` is answered only after
 * {@link SLOT_SLOW_VIEW_DELAY_MS}, past the widget's 5 s limit, so the slot must give way to its note.
 *
 * @type {Record<string, { schema: number, blocks: Record<string, unknown>[] }>}
 */
export const SLOT_WIDGET_VIEWS = {
  ok: { schema: 1, blocks: [{ kind: 'text', text: 'Site is live' }] },
  broken: { schema: 1, blocks: [{ kind: 'tabs', tabs: null }] },
  slow: { schema: 1, blocks: [{ kind: 'text', text: 'Slow' }] },
  backups: { schema: 1, blocks: [{ kind: 'stat', label: 'Backups', source: { route: { method: 'get', path: '/backups/{serviceId}' }, field: 'status' } }] },
}

/** How long the stub holds the `slow` widget's view, in milliseconds: past the widget's 5000 ms limit. */
export const SLOT_SLOW_VIEW_DELAY_MS = 8000

/** The plugin that serves {@link SERVICE_PANEL}'s server: it ships an icon, which the stub answers at the plugin icon route. */
export const PANEL_PLUGIN = { id: 'e2e-panel', name: 'E2E Panel', iconVersion: '1.0.0' }

/** The address the stub's panel sign-in answers with: an https address on the service's own server. */
export const PANEL_SSO_URL = 'https://panel.e2e.test/sso-session'

/** An active hosting service on a server that a panel plugin serves (no domain, for the same reason as {@link SERVICE_MANAGED}). */
export const SERVICE_PANEL = {
  id: 26,
  productId: PLAN.id,
  productName: PLAN.name,
  billingCycle: 'monthly',
  status: 'Active',
  nextRenewalAt: '2030-02-01T00:00:00Z',
  domain: null,
  username: 'e2epanel',
  price: 5,
  firstPaymentAmount: 5,
  paymentMethod: null,
  server: { name: 'e2e-server', hostname: 'panel.e2e.test', ipAddress: null, webmailAddress: null, panelPlugin: PANEL_PLUGIN },
  createdAt: '2030-01-01T00:00:00Z',
  suspensionSource: null,
  usage: null,
}

/** What the stub answers for the panel of {@link SERVICE_PANEL_BY_HAND}: how to sign in by hand, with no password. */
export const PANEL_LOGIN_DETAILS = {
  username: 'e2ehand',
  domain: 'hand.e2e.test',
  serverAddress: '203.0.113.9',
  loginUrl: 'https://panel.e2e.test:8083/login/',
}

/** An active hosting service whose panel cannot sign anybody in: its sign-in answers "not supported" and its login details are shown instead. */
export const SERVICE_PANEL_BY_HAND = {
  id: 27,
  productId: PLAN.id,
  productName: PLAN.name,
  billingCycle: 'monthly',
  status: 'Active',
  nextRenewalAt: '2030-02-01T00:00:00Z',
  domain: null,
  username: 'e2ehand',
  price: 5,
  firstPaymentAmount: 5,
  paymentMethod: null,
  server: { name: 'e2e-server-hand', hostname: 'panel.e2e.test', ipAddress: null, webmailAddress: null, panelPlugin: null },
  createdAt: '2030-01-01T00:00:00Z',
  suspensionSource: null,
  usage: null,
}

/** The actions the stub offers for {@link SERVICE_VIRTUAL_SERVER}, as the API names them: every one the card can draw. */
export const VIRTUAL_SERVER_ACTIONS = ['start', 'stop', 'reboot', 'rebuild', 'root-password', 'console', 'usage']

/** The image the rebuild spec picks: not the first one listed, so the choice is the reader's, not a default. */
export const VIRTUAL_SERVER_REBUILD_IMAGE = { id: 'img-debian', name: 'Debian 12' }

/** The images the stub lists for a rebuild of {@link SERVICE_VIRTUAL_SERVER}. */
export const VIRTUAL_SERVER_IMAGES = [
  { id: 'img-ubuntu', name: 'Ubuntu 24.04' },
  VIRTUAL_SERVER_REBUILD_IMAGE,
]

/** The root password the stub answers to a rebuild and to a reset: shown once, then gone. */
export const VIRTUAL_SERVER_PASSWORD = 'e2e-Root-Passw0rd'

/** The address the stub answers to a console request: an https address that is opened in a new window and never drawn on the page. */
export const VIRTUAL_SERVER_CONSOLE_URL = 'https://console.e2e.test/session/e2e-token'

/** What the stub's platform reports for {@link SERVICE_VIRTUAL_SERVER} while it runs; the state follows the power actions. Sizes are bytes. */
export const VIRTUAL_SERVER_USAGE = {
  cpuPercent: 12.5,
  memoryUsedBytes: 1073741824,
  memoryLimitBytes: 2147483648,
  diskUsedBytes: 10737418240,
  diskLimitBytes: 42949672960,
  bandwidthUsedBytes: 5368709120,
  bandwidthLimitBytes: 1099511627776,
  readAt: '2030-01-15T00:00:00Z',
}

/** An active service that is a virtual server: the card of server controls is shown for it and for no other (no domain, for the same reason as {@link SERVICE_MANAGED}). */
export const SERVICE_VIRTUAL_SERVER = {
  id: 28,
  productId: PLAN.id,
  productName: PLAN.name,
  billingCycle: 'monthly',
  status: 'Active',
  nextRenewalAt: '2030-02-01T00:00:00Z',
  domain: null,
  username: 'e2evps',
  price: 5,
  firstPaymentAmount: 5,
  paymentMethod: null,
  server: { name: 'e2e-vps', hostname: 'vps.e2e.test', ipAddress: null, webmailAddress: null, panelPlugin: null },
  createdAt: '2030-01-01T00:00:00Z',
  suspensionSource: null,
  usage: null,
}

/** An active certificate service that still waits for the customer to order its certificate (no domain, for the same reason as {@link SERVICE_MANAGED}). */
export const SERVICE_CERTIFICATE = {
  id: 31,
  productId: PLAN.id,
  productName: 'Organization TLS',
  productType: 'Ssl',
  billingCycle: 'monthly',
  status: 'Active',
  nextRenewalAt: '2031-01-01T00:00:00Z',
  domain: null,
  username: null,
  price: 40,
  firstPaymentAmount: 40,
  paymentMethod: null,
  server: null,
  createdAt: '2030-01-01T00:00:00Z',
  suspensionSource: null,
  usage: null,
  licenceBinding: null,
}

/** A certificate service whose certificate is already issued. */
export const SERVICE_CERTIFICATE_ISSUED = { ...SERVICE_CERTIFICATE, id: 32, productName: 'Standard TLS' }

/** The certificate product of {@link SERVICE_CERTIFICATE}: organization validated, so the order asks for the organization. */
export const CERTIFICATE_PRODUCT_ORGANIZATION = {
  id: 'tls-ov',
  name: 'Organization TLS',
  validationLevel: 'Organization',
  coverage: 'MultiDomain',
  maxSans: 3,
  termsMonths: [12],
  cost: 40,
  currency: 'USD',
}

/** The certificate product of {@link SERVICE_CERTIFICATE_ISSUED}: domain validated. */
export const CERTIFICATE_PRODUCT_DOMAIN = {
  id: 'tls-dv',
  name: 'Standard TLS',
  validationLevel: 'Domain',
  coverage: 'MultiDomain',
  maxSans: 3,
  termsMonths: [12],
  cost: 10,
  currency: 'USD',
}

/** A throwaway certificate signing request; no private key exists anywhere in the suite. */
export const CERTIFICATE_CSR = '-----BEGIN CERTIFICATE REQUEST-----\nMIIBVjCBwAIBADAWMRQwEgYDVQQDDAtleGFtcGxlLmNvbTBZ\n-----END CERTIFICATE REQUEST-----'

/** The files the stub serves for the issued certificate. */
export const CERTIFICATE_FILES = {
  certificatePem: '-----BEGIN CERTIFICATE-----\nLEAF\n-----END CERTIFICATE-----',
  chainPem: '-----BEGIN CERTIFICATE-----\nCHAIN\n-----END CERTIFICATE-----',
  serialNumber: 'AB:CD:01',
  notBefore: '2030-01-01T00:00:00Z',
  notAfter: '2031-01-01T00:00:00Z',
}
