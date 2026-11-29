/**
 * A configured currency, its display and rate shape, and the payloads the admin
 * currencies page sends back to `/api/admin/currencies`.
 */

/** An amount of money together with the currency it is held in. */
export interface CurrencyAmount {
  /** The amount, in `currency`. */
  amount: number
  /** ISO 4217 alpha code of the currency. */
  currency: string
}

/** A configured currency as the admin currencies page sees it, rate included. */
export interface CurrencyDto {
  /** ISO 4217 alpha code, upper case. */
  code: string
  /** ISO 4217 numeric code, three digits. */
  numeric: string
  /** Text printed before a formatted amount, e.g. "$". */
  prefix: string
  /** Text printed after a formatted amount, e.g. " ֏". */
  suffix: string
  /** Decimal places an amount is rounded and shown to. */
  decimals: number
  /** How much of the base one unit of this currency is worth. */
  rateToBase: number
  /** When the rate last changed (a refresh, a manual edit or a base switch), ISO date-time; null until it has. */
  rateUpdatedAt: string | null
  /** Whether the rate is pinned by hand, so the daily update and the update button skip it. */
  isRateManual: boolean
  /** Whether this is the base currency; exactly one row is. */
  isBase: boolean
  /** Whether new clients may still choose it. */
  isEnabled: boolean
}

/** Body sent to `PUT /api/admin/currencies/{code}` to create or rewrite a currency. */
export interface UpsertCurrencyPayload {
  /** ISO 4217 numeric code, three digits. Read only on creation. */
  numeric: string
  /** Text printed before a formatted amount, e.g. "$". */
  prefix: string
  /** Text printed after a formatted amount, e.g. " ֏". */
  suffix: string
  /** Decimal places an amount is rounded and shown to. */
  decimals: number
  /** How much of the base one unit of this currency is worth; ignored for the base itself. */
  rateToBase: number
  /** Whether new clients may choose it. The base cannot be switched off. */
  isEnabled: boolean
}

/** What the currency form submits: the currency's code plus the body that creates or rewrites it. */
export interface SaveCurrencyPayload extends UpsertCurrencyPayload {
  /** ISO 4217 alpha code, any case; the key of the currency, fixed once it exists. */
  code: string
}

/** Result of `POST /api/admin/currencies/update-rates`. */
export interface UpdateExchangeRatesResult {
  /** Codes whose rate was rewritten from the source's quote. */
  updated: string[]
  /** Codes the source did not quote; their stored rate was left alone. */
  missing: string[]
  /** Codes skipped because their rate is pinned by hand. */
  manual: string[]
}

/** Closed set of the ISO 4217 currency codes this panel can price in, as the API sends them. */
export const CurrencyCode = {
  /** Armenian dram. */
  Amd: 'AMD',
  /** US dollar. */
  Usd: 'USD',
  /** Euro. */
  Eur: 'EUR',
  /** Pound sterling. */
  Gbp: 'GBP',
  /** Russian rouble. */
  Rub: 'RUB',
} as const

/** One of the currency codes. */
export type CurrencyCode = (typeof CurrencyCode)[keyof typeof CurrencyCode]

/** Closed set of values of the `billing.exchange_rates.provider` setting; the strings are the stored values. */
export const ExchangeRateProvider = {
  /** The Central Bank of Armenia's daily bulletin, the default. */
  Cba: 'Cba',
  /** The European Central Bank's daily reference rates. */
  Ecb: 'Ecb',
} as const

/** One of the {@link ExchangeRateProvider} values. */
export type ExchangeRateProvider = (typeof ExchangeRateProvider)[keyof typeof ExchangeRateProvider]
