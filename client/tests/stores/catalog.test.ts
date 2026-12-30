/**
 * Tests for `stores/catalog.ts`, through the real catalogue API composable, the real currency store and the
 * transport against a stub server.
 *
 * The store, not the public pages, owns the product lists, the loading flag and the failure
 * sentence, and it always asks for prices in the payer's own currency, so these assertions pin
 * the contract the pages render from. The payer is whoever the currency store says it is: the base
 * currency of the loaded list, or the guest's selection among them.
 *
 * @module tests/stores/catalog.test
 */

import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { CatalogPath } from '../helpers/catalogPaths'
import { queryOf, requestsTo, routeTable } from '../helpers/stubRoutes'
import type { StubRouteTable } from '../helpers/stubRoutes'
import type { StubServer } from '../helpers/stubServer'
import { startTransport } from '../helpers/stubTransport'
import { useCatalogStore } from '~/stores/catalog'
import { useCurrencyStore } from '~/stores/currency'
import { HttpMethod } from '~/types/httpmethod'
import type { BillingCurrency } from '~/types/currency'
import { balancedColumns, lastRowSize } from '~/utils/balancedGrid'
import { formatMoney } from '~/utils/formatMoney'

/** The stub playing the BFF. */
let stub: StubServer

/** The replies the stub gives, by `METHOD /path`; each test fills the ones it needs. */
let table: StubRouteTable

/** The product list read. */
const PRODUCTS_PATH = '/api/portal/public/products'

/** The domain product read, as a table key. */
const DOMAIN_PRODUCT_ROUTE = `${HttpMethod.Get} ${CatalogPath.DomainProduct}`

/** The product list read, as a table key. */
const PRODUCTS_ROUTE = `${HttpMethod.Get} ${PRODUCTS_PATH}`

/** The product group list read. */
const GROUPS_PATH = '/api/portal/public/product-groups'

/** The product group list read, as a table key. */
const GROUPS_ROUTE = `${HttpMethod.Get} ${GROUPS_PATH}`

/** The product bundle list read, as a table key. */
const BUNDLES_ROUTE = `${HttpMethod.Get} ${CatalogPath.ProductBundles}`

/** An API refusal as `apiErrorMessage` reads it. */
const refusal = { status: 400, body: { detail: 'Catalogue unavailable.' } }

/** The base currency of the operator, whose prices the plan cards are formatted in. */
const usd: BillingCurrency = { code: 'USD', numeric: '840', prefix: '$', suffix: '', decimals: 2, isBase: true }

/** A second currency a guest can switch to. */
const amd: BillingCurrency = { code: 'AMD', numeric: '051', prefix: '', suffix: ' AMD', decimals: 0, isBase: false }

/**
 * Makes the payer the guest of an operator that bills in {@link usd} and {@link amd}: the currency store holds the
 * list and the payer pays in the base currency until a test selects another.
 */
const seedCurrencies = (): void => {
  useCurrencyStore().currencies = [usd, amd]
}

/**
 * The query string of the first request the stub received for a path.
 *
 * @param path - The path, without query.
 * @returns The query parameters; empty when the path was never requested.
 */
const firstQueryTo = (path: string): Record<string, string> => {
  const first = requestsTo(stub.requests, path)[0]
  return first === undefined ? {} : queryOf(first)
}

beforeEach(async () => {
  setActivePinia(createPinia())
  seedCurrencies()
  table = {}
  stub = await startTransport(routeTable(table))
})

afterEach(async () => {
  await stub.close()
})

describe('useCatalogStore.loadProducts', () => {
  it('asks for the filter in the payer currency and keeps the list', async () => {
    table[PRODUCTS_ROUTE] = { body: [{ id: 1, name: 'Starter' }] }
    const store = useCatalogStore()

    const list = await store.loadProducts({ gid: 1 })

    expect(firstQueryTo(PRODUCTS_PATH)).toEqual({ gid: '1', currency: 'USD' })
    expect(list).toEqual([{ id: 1, name: 'Starter' }])
    expect(store.productsFor({ gid: 1 })).toEqual(list)
    expect(store.loading).toBe(false)
    expect(store.error).toBe('')
  })

  it('omits the currency while the payer currency is not known yet', async () => {
    useCurrencyStore().currencies = []
    table[PRODUCTS_ROUTE] = { body: [] }
    const store = useCatalogStore()

    await store.loadProducts({ gids: '1,3' })

    expect(firstQueryTo(PRODUCTS_PATH)).toEqual({ gids: '1,3' })
  })

  it('shows the list while the payer currency is not known yet, whatever currency it is priced in (#1677)', async () => {
    // The server render has no currencies: the configure page showed "Product not found" for a product that exists.
    useCurrencyStore().currencies = []
    table[PRODUCTS_ROUTE] = { body: [{ id: 2, name: 'Starter', pricingCurrency: 'USD' }] }
    const store = useCatalogStore()

    const list = await store.loadProducts({ pid: 2 })

    expect(list).toEqual([{ id: 2, name: 'Starter', pricingCurrency: 'USD' }])
    expect(store.productsFor({ pid: 2 })[0]?.name).toBe('Starter')
  })

  it('keeps one list per filter and per currency', async () => {
    /**
     * Answers each currency its own list, as the backend prices per currency.
     *
     * @param request - The product read.
     * @returns The reply.
     */
    table[PRODUCTS_ROUTE] = request => ({ body: queryOf(request).currency === 'AMD' ? [{ id: 2 }] : [{ id: 1 }] })
    const store = useCatalogStore()
    const currencies = useCurrencyStore()

    await store.loadProducts({ gid: 1 })
    currencies.selectedCode = 'AMD'
    await store.loadProducts({ gid: 1 })

    expect(store.productsFor({ gid: 1 })).toEqual([{ id: 2 }])
    currencies.selectedCode = 'USD'
    expect(store.productsFor({ gid: 1 })).toEqual([{ id: 1 }])
  })

  it('never pairs one currency\'s amounts with another\'s sign: a list is kept under the currency it was priced in', async () => {
    // A signed-in client is priced in their own currency whatever the request says: asked for USD, the API answers AMD.
    table[PRODUCTS_ROUTE] = { body: [{ id: 1, name: 'Starter', pricing: { monthly: 1078 }, pricingCurrency: 'AMD' }] }
    const store = useCatalogStore()
    const currencies = useCurrencyStore()

    const list = await store.loadProducts({ gid: 1 })

    expect(firstQueryTo(PRODUCTS_PATH)).toEqual({ gid: '1', currency: 'USD' })
    expect(list).toEqual([])
    expect(store.productsFor({ gid: 1 })).toEqual([])
    currencies.selectedCode = 'AMD'
    expect(store.productsFor({ gid: 1 })[0]?.pricing?.monthly).toBe(1078)
  })

  it('tells a product priced in another currency apart from no product at all (#1677)', async () => {
    // productsFor answers empty for both; the configure page showed "Product not found" for the first.
    table[PRODUCTS_ROUTE] = { body: [{ id: 1, name: 'Starter', pricingCurrency: 'AMD' }] }
    const store = useCatalogStore()

    expect(store.hasProductsInAnyCurrency({ gid: 1 })).toBe(false)
    await store.loadProducts({ gid: 1 })

    expect(store.productsFor({ gid: 1 })).toEqual([])
    expect(store.hasProductsInAnyCurrency({ gid: 1 })).toBe(true)
    expect(store.hasProductsInAnyCurrency({ gid: 12 })).toBe(false)
  })

  it('does not count an empty list as products in some currency', async () => {
    table[PRODUCTS_ROUTE] = { body: [] }
    const store = useCatalogStore()

    await store.loadProducts({ pid: 9 })

    expect(store.hasProductsInAnyCurrency({ pid: 9 })).toBe(false)
  })

  it('shows no price at all while the read hangs or after it fails', async () => {
    table[PRODUCTS_ROUTE] = refusal
    const store = useCatalogStore()

    await store.loadProducts({ gid: 1 })

    expect(store.productsFor({ gid: 1 })).toEqual([])
  })

  it('keeps the API sentence and an empty list when the read is refused', async () => {
    table[PRODUCTS_ROUTE] = refusal
    const store = useCatalogStore()

    const list = await store.loadProducts({ gid: 1 })

    expect(list).toEqual([])
    expect(store.error).toBe('Catalogue unavailable.')
    expect(store.loading).toBe(false)
  })

  it('clears the previous sentence when the next read succeeds', async () => {
    table[PRODUCTS_ROUTE] = refusal
    const store = useCatalogStore()

    await store.loadProducts()
    table[PRODUCTS_ROUTE] = { body: [] }
    await store.loadProducts()

    expect(store.error).toBe('')
  })

  it('reads the domain product from the API, which finds it by its type and not by its name', async () => {
    table[DOMAIN_PRODUCT_ROUTE] = { body: { id: 9 } }
    const store = useCatalogStore()
    expect(store.domainProductId).toBeNull()

    await store.loadDomainProduct()

    expect(store.domainProductId).toBe(9)
    expect(store.domainProductError).toBe('')
    expect(requestsTo(stub.requests, CatalogPath.Products)).toHaveLength(0)
  })

  it('words the refusal when no domain product is configured and offers no id', async () => {
    table[DOMAIN_PRODUCT_ROUTE] = { status: 503, body: { type: 'DOMAIN_PRODUCT_NOT_CONFIGURED', detail: 'Domains cannot be ordered here.' } }
    const store = useCatalogStore()

    const product = await store.loadDomainProduct()

    expect(product).toBeNull()
    expect(store.domainProductId).toBeNull()
    expect(store.domainProductError).toBe('Domains cannot be ordered here.')
  })

  it('forgets a refusal and a product once the next read succeeds', async () => {
    table[DOMAIN_PRODUCT_ROUTE] = { status: 503, body: { detail: 'Not now.' } }
    const store = useCatalogStore()
    await store.loadDomainProduct()

    table[DOMAIN_PRODUCT_ROUTE] = { body: { id: 4 } }
    await store.loadDomainProduct()

    expect(store.domainProductError).toBe('')
    expect(store.domainProductId).toBe(4)
  })
})

describe('useCatalogStore product families', () => {
  /** The groups the API answers with: hosting, one family and an empty group. */
  const groups = [
    { id: 3, name: 'Alpha Suite', productCount: 2 },
    { id: 4, name: 'Beta Kit', productCount: 0 },
    { id: 1, name: 'Web Hosting', productCount: 3 },
  ]

  it('keeps the groups and leaves the sentence empty when the read succeeds', async () => {
    table[GROUPS_ROUTE] = { body: groups }
    const store = useCatalogStore()

    await store.loadProductGroups()

    expect(store.productGroups).toEqual(groups)
    expect(store.error).toBe('')
  })

  it('shows only active, non-empty groups as families, with hosting first', async () => {
    table[GROUPS_ROUTE] = { body: groups }
    const store = useCatalogStore()

    await store.loadProductGroups()

    expect(store.familyGroups.map(group => group.id)).toEqual([1, 3])
  })

  it('reads the products of the family groups in the payer currency and keeps them', async () => {
    table[GROUPS_ROUTE] = { body: groups }
    table[PRODUCTS_ROUTE] = { body: [{ id: 10, groupId: 3, name: 'Alpha Suite' }] }
    const store = useCatalogStore()

    const products = await store.loadFamilies()

    expect(firstQueryTo(PRODUCTS_PATH)).toEqual({ gids: '1,3', currency: 'USD' })
    expect(products).toHaveLength(1)
    expect(store.familyProducts).toEqual(products)
  })

  it('lists no product that is bought once among the family products', async () => {
    table[GROUPS_ROUTE] = { body: groups }
    table[PRODUCTS_ROUTE] = {
      body: [
        { id: 1, name: 'Plan', gid: 1, pricing: { monthly: 5 } },
        { id: 2, name: 'Pack', gid: 1, pricing: { monthly: 9 }, isOneTime: true }
      ]
    }
    const store = useCatalogStore()

    await store.loadFamilies()

    expect(store.familyProducts.map(product => product.id)).toEqual([1])
  })

  it('asks for no products while there is no family, so the endpoint is not asked for everything', async () => {
    table[GROUPS_ROUTE] = { body: [groups[1]] }
    const store = useCatalogStore()

    expect(await store.loadFamilies()).toEqual([])
    expect(requestsTo(stub.requests, PRODUCTS_PATH)).toHaveLength(0)
    expect(store.familyProducts).toEqual([])
  })

  it('shares one read between callers that ask while it is in flight, and reads again afterwards', async () => {
    table[GROUPS_ROUTE] = { body: [groups[1]] }
    const store = useCatalogStore()

    const [first, second] = await Promise.all([store.loadFamilies(), store.loadFamilies()])

    expect(first).toBe(second)
    expect(requestsTo(stub.requests, GROUPS_PATH)).toHaveLength(1)

    await store.loadFamilies()
    expect(requestsTo(stub.requests, GROUPS_PATH)).toHaveLength(2)
  })

  it('keeps the API sentence and no families when the groups cannot be read', async () => {
    table[GROUPS_ROUTE] = refusal
    const store = useCatalogStore()

    expect(await store.loadFamilies()).toEqual([])
    expect(store.productGroups).toEqual([])
    expect(store.error).toBe('Catalogue unavailable.')
  })
})

describe('useCatalogStore.planCards', () => {
  it('maps hosting plans to priced cards with the page-supplied link', async () => {
    table[PRODUCTS_ROUTE] = {
      body: [
        { id: 5, name: 'Pro', description: 'Fast hosting', pricing: { monthly: 12, annual: 120 } },
        { id: 6, name: 'Free', description: '', pricing: { monthly: 0, annual: 0 } },
        { id: 7, name: 'Quote', description: '', pricing: null }
      ]
    }
    const store = useCatalogStore()
    await store.loadHostingPlans()

    const cards = store.planCards(id => `/en/configure/${id}`)

    expect(cards[1]).toMatchObject({
      id: 5,
      name: 'Pro',
      description: 'Fast hosting',
      isFree: false,
      priceMonthly: formatMoney(12, usd),
      priceAnnual: formatMoney(10, usd),
      href: '/en/configure/5'
    })
    expect(cards[0]?.isFree).toBe(true)
    expect(cards[2]).toMatchObject({ isFree: false, priceMonthly: '—', priceAnnual: '—' })
  })

  it('prices a card per month on every cycle the product is sold on and leaves the others out', async () => {
    table[PRODUCTS_ROUTE] = {
      body: [
        { id: 5, name: 'Pro', description: '', pricing: { monthly: 12, quarterly: 30, semiAnnual: 54, annual: null, biennial: 192 } }
      ]
    }
    const store = useCatalogStore()
    await store.loadHostingPlans()

    const [card] = store.planCards(id => `/${id}`)

    expect(card?.cyclePrices).toEqual({
      monthly: formatMoney(12, usd),
      quarterly: formatMoney(10, usd),
      semiAnnual: formatMoney(9, usd),
      biennial: formatMoney(8, usd)
    })
    expect(card?.cyclePrices.annual).toBeUndefined()
  })

  it('gives a product with no pricing no cycle prices', async () => {
    table[PRODUCTS_ROUTE] = { body: [{ id: 7, name: 'Quote', description: '', pricing: null }] }
    const store = useCatalogStore()
    await store.loadHostingPlans()

    expect(store.planCards(id => `/${id}`)[0]?.cyclePrices).toEqual({})
  })

  it('lists a plan\'s own specification lines when its description carries no feature lines', async () => {
    table[PRODUCTS_ROUTE] = {
      body: [
        { id: 5, name: 'Pro', description: 'Fast hosting', pricing: { monthly: 12, annual: 120 } },
        { id: 6, name: 'Plus', description: 'Faster', pricing: { monthly: 20, annual: 200 } }
      ]
    }
    const store = useCatalogStore()
    await store.loadHostingPlans()

    const cards = store.planCards(id => `/${id}`, [
      { id: 1, productId: 5, label: 'Storage', value: '50 GB', sortOrder: 0 },
      { id: 2, productId: 6, label: 'Storage', value: '90 GB', sortOrder: 0 }
    ])

    expect(cards.map(card => card.features)).toEqual([['Storage: 50 GB'], ['Storage: 90 GB']])
  })

  it('orders plans by price, cheapest first, when the API gives no sort order', async () => {
    table[PRODUCTS_ROUTE] = {
      body: [
        { id: 1, name: 'Business', pricing: { monthly: 9.99, annual: 99 } },
        { id: 2, name: 'Starter', pricing: { monthly: 4.99, annual: 49 } },
        { id: 3, name: 'Pro', pricing: { monthly: 19.99, annual: 199 } },
        { id: 4, name: 'Quote', pricing: null }
      ]
    }
    const store = useCatalogStore()
    await store.loadHostingPlans()

    expect(store.planCards(id => `/${id}`).map(card => card.name)).toEqual(['Starter', 'Business', 'Pro', 'Quote'])
  })

  it('lets an explicit sort order win over price', async () => {
    table[PRODUCTS_ROUTE] = {
      body: [
        { id: 1, name: 'Cheap', sortOrder: 2, pricing: { monthly: 1, annual: 10 } },
        { id: 2, name: 'Dear', sortOrder: 1, pricing: { monthly: 50, annual: 500 } },
        { id: 3, name: 'Unordered', pricing: { monthly: 0.5, annual: 5 } }
      ]
    }
    const store = useCatalogStore()
    await store.loadHostingPlans()

    expect(store.planCards(id => `/${id}`).map(card => card.name)).toEqual(['Dear', 'Cheap', 'Unordered'])
  })

  it('marks only the first featured paid plan, in display order, as recommended', async () => {
    table[PRODUCTS_ROUTE] = {
      body: [
        { id: 1, name: 'Free', isFeatured: true, sortOrder: 0, pricing: { monthly: 0, annual: 0 } },
        { id: 2, name: 'Late', isFeatured: true, sortOrder: 5, pricing: { monthly: 9, annual: 90 } },
        { id: 3, name: 'Early', isFeatured: true, sortOrder: 2, pricing: { monthly: 19, annual: 190 } },
        { id: 4, name: 'Plain', sortOrder: 3, pricing: { monthly: 29, annual: 290 } }
      ]
    }
    const store = useCatalogStore()
    await store.loadHostingPlans()

    const cards = store.planCards(id => `/${id}`)

    expect(cards.filter(card => card.isFeatured).map(card => card.name)).toEqual(['Early'])
  })

  it('marks no plan when none is featured', async () => {
    table[PRODUCTS_ROUTE] = {
      body: [
        { id: 1, name: 'A', pricing: { monthly: 5, annual: 50 } },
        { id: 2, name: 'B', isFeatured: false, pricing: { monthly: 9, annual: 90 } }
      ]
    }
    const store = useCatalogStore()
    await store.loadHostingPlans()

    expect(store.planCards(id => `/${id}`).some(card => card.isFeatured)).toBe(false)
  })

  it('shows prod-shaped plans (no featured flag, default sort order) without a badge, ordered by price, in a balanced grid', async () => {
    // Real operator plans: every sortOrder is the default 0, nothing is featured, the API order is arbitrary.
    table[PRODUCTS_ROUTE] = {
      body: [
        { id: 14, name: 'Business', sortOrder: 0, pricing: { monthly: 15, annual: 150 } },
        { id: 11, name: 'Free', sortOrder: 0, pricing: { monthly: 0, annual: 0 } },
        { id: 16, name: 'Agency', sortOrder: 0, pricing: { monthly: 40, annual: 400 } },
        { id: 12, name: 'Starter', sortOrder: 0, pricing: { monthly: 5, annual: 50 } },
        { id: 15, name: 'Pro', sortOrder: 0, pricing: { monthly: 25, annual: 250 } },
        { id: 13, name: 'Webmaster', sortOrder: 0, pricing: { monthly: 9, annual: 90 } }
      ]
    }
    const store = useCatalogStore()
    await store.loadHostingPlans()

    const cards = store.planCards(id => `/${id}`)

    expect(cards.map(card => card.name)).toEqual(['Free', 'Starter', 'Webmaster', 'Business', 'Pro', 'Agency'])
    expect(cards.some(card => card.isFeatured)).toBe(false)
    expect(balancedColumns(cards.length)).toBe(3)
    expect(lastRowSize(cards.length, balancedColumns(cards.length))).toBe(3)
  })

  it('has no cards before the plans were read', () => {
    expect(useCatalogStore().planCards(id => `/${id}`)).toEqual([])
  })
})

describe('useCatalogStore reference data', () => {
  it('keeps specification lines per product group', async () => {
    table[`${HttpMethod.Get} /api/portal/public/product-features`] = { body: [{ id: 1, productId: 5, label: 'Disk', value: '10 GB', sortOrder: 0 }] }
    const store = useCatalogStore()

    await store.loadProductFeatures(1)

    expect(firstQueryTo('/api/portal/public/product-features')).toEqual({ gid: '1' })
    expect(store.featuresFor(1)).toHaveLength(1)
    expect(store.featuresFor(2)).toEqual([])
  })

  it('reads the slides in the given language', async () => {
    table[`${HttpMethod.Get} /api/portal/public/slides`] = { body: [{ id: 1, title: 'Hello' }] }
    const store = useCatalogStore()

    await store.loadSlides('hy')

    expect(firstQueryTo('/api/portal/public/slides')).toEqual({ lang: 'hy' })
    expect(store.slides).toEqual([{ id: 1, title: 'Hello' }])
  })

  it('reads the countries and empties the list when the read is refused', async () => {
    const countriesRoute = `${HttpMethod.Get} /api/portal/public/countries`
    table[countriesRoute] = { body: [{ value: 'AM', label: 'Armenia' }] }
    const store = useCatalogStore()

    await store.loadCountries()
    expect(store.countries).toEqual([{ value: 'AM', label: 'Armenia' }])

    table[countriesRoute] = refusal
    await store.loadCountries()
    expect(store.countries).toEqual([])
    expect(store.error).toBe('Catalogue unavailable.')
  })

  it('reads the TLD price table in the payer currency and nulls it on a refusal', async () => {
    const tldRoute = `${HttpMethod.Get} /api/portal/public/tld-pricing`
    table[tldRoute] = { body: { currency: { code: 'USD', prefix: '$' }, pricing: {} } }
    const store = useCatalogStore()

    await store.loadTldPricing()
    expect(firstQueryTo('/api/portal/public/tld-pricing')).toEqual({ currency: 'USD' })
    expect(store.tldPricing).toMatchObject({ currency: { code: 'USD' } })

    table[tldRoute] = refusal
    await store.loadTldPricing()
    expect(store.tldPricing).toBeNull()
  })
})

describe('useCatalogStore keeps what it read when a refresh fails', () => {
  it('keeps the groups and the family products after a refused refresh', async () => {
    table[GROUPS_ROUTE] = { body: [{ id: 1, name: 'Web Hosting', productCount: 1 }] }
    table[PRODUCTS_ROUTE] = { body: [{ id: 10, groupId: 1, name: 'Plan' }] }
    const store = useCatalogStore()
    await store.loadFamilies()

    table[GROUPS_ROUTE] = { status: 400 }
    table[PRODUCTS_ROUTE] = { status: 400 }
    const again = await store.loadFamilies()

    expect(store.familyGroups).toHaveLength(1)
    expect(again).toHaveLength(1)
    expect(store.familyProducts).toHaveLength(1)
    expect(store.error).not.toBe('')
  })

  it('does not hand a caller the read that was started for another currency', async () => {
    table[GROUPS_ROUTE] = { body: [{ id: 1, name: 'Web Hosting', productCount: 1 }] }
    table[PRODUCTS_ROUTE] = { body: [] }
    const store = useCatalogStore()

    const forUsd = store.loadFamilies()
    useCurrencyStore().selectedCode = 'AMD'
    const forAmd = store.loadFamilies()
    await Promise.all([forUsd, forAmd])

    // Two reads ran: the second caller was not given the first one's promise.
    expect(requestsTo(stub.requests, GROUPS_PATH)).toHaveLength(2)
    expect(requestsTo(stub.requests, PRODUCTS_PATH)).toHaveLength(2)
    expect(store.familyProducts).toEqual([])
  })
})

describe('useCatalogStore bundles', () => {
  it('reads the active bundles and finds one by its id', async () => {
    table[BUNDLES_ROUTE] = { body: [{ id: 4, name: 'Starter pack' }, { id: 5, name: 'Pro pack' }] }
    const store = useCatalogStore()

    await store.loadBundles()

    expect(store.bundles).toHaveLength(2)
    expect(store.bundleFor(5)).toMatchObject({ name: 'Pro pack' })
    expect(store.bundleFor(9)).toBeNull()
  })

  it('keeps the bundles it read and the API sentence when a refresh is refused', async () => {
    const replies = [{ body: [{ id: 4, name: 'Starter pack' }] }, refusal]
    table[BUNDLES_ROUTE] = () => replies.shift() ?? refusal
    const store = useCatalogStore()
    await store.loadBundles()

    const list = await store.loadBundles()

    expect(list).toEqual([{ id: 4, name: 'Starter pack' }])
    expect(store.error).toBe('Catalogue unavailable.')
  })
})

describe('useCatalogStore product choices', () => {
  /** The locations read of product 2, as a table key. */
  const LOCATIONS_ROUTE = `${HttpMethod.Get} ${PRODUCTS_PATH}/2/locations`

  /** The order-requirements read of product 2, as a table key. */
  const REQUIREMENTS_ROUTE = `${HttpMethod.Get} ${PRODUCTS_PATH}/2/order-requirements`

  it('reads the locations a product lets the client choose from', async () => {
    table[LOCATIONS_ROUTE] = { body: [{ id: 'fra', name: 'Frankfurt' }] }

    expect(await useCatalogStore().loadProductLocations(2)).toEqual([{ id: 'fra', name: 'Frankfurt' }])
  })

  it('answers null when the locations cannot be read', async () => {
    table[LOCATIONS_ROUTE] = { status: 500 }

    expect(await useCatalogStore().loadProductLocations(2)).toBeNull()
  })

  it('reads what an order must carry', async () => {
    table[REQUIREMENTS_ROUTE] = { body: { sshKeyRequired: true } }

    expect(await useCatalogStore().loadOrderRequirements(2)).toEqual({ sshKeyRequired: true })
  })

  it('asks for nothing extra when the requirements cannot be read', async () => {
    table[REQUIREMENTS_ROUTE] = { status: 500 }

    expect(await useCatalogStore().loadOrderRequirements(2)).toEqual({ sshKeyRequired: false })
  })
})
