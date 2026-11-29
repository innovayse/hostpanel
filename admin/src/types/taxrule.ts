/**
 * A tax rule and the body the admin tax rules page sends to `/api/admin/tax-rules`.
 */

/** The kind of tax a rule charges; a label, it does not change how the rate is applied. The values are the wire names. */
export enum TaxType {
  /** Value added tax. */
  Vat = 'Vat',
  /** Goods and services tax. */
  Gst = 'Gst',
  /** Sales tax. */
  SalesTax = 'SalesTax',
  /** Any other tax. */
  Other = 'Other',
}

/** Which clients a tax rule applies to; a client with a tax ID is a business, any other client an individual. The values are the wire names. */
export enum TaxRuleAudience {
  /** Every client. */
  All = 'All',
  /** Clients without a tax ID. */
  Individuals = 'Individuals',
  /** Clients with a tax ID. */
  Businesses = 'Businesses',
}

/** A tax rule as the admin tax rules page sees it. */
export interface TaxRuleDto {
  /** Rule primary key. */
  id: number
  /** Display name of the rule. */
  name: string
  /** ISO 3166-1 alpha-2 country code, upper case; null for the default rule that covers every country no other rule matches. */
  country: string | null
  /** The region the rule is limited to, or null for a country-wide or default rule. */
  region: string | null
  /** Tax rate in percent, from 0 to 100. */
  ratePercent: number
  /** Whether new invoices use the rule. */
  isEnabled: boolean
  /** The kind of tax the rule charges. */
  type: TaxType
  /** Which clients the rule applies to. */
  appliesTo: TaxRuleAudience
}

/** What narrows the tax rule list: the search text and the enabled filter; each member left out means no narrowing. */
export interface TaxRuleListFilters {
  /** Search term over the name, country and region; empty for none. */
  search?: string
  /** Keep only the rules new invoices use (true) or the ones switched off (false). */
  enabled?: boolean
}

/** Filter and paging of the tax rule list. */
export interface TaxRuleFilter extends TaxRuleListFilters {
  /** Page, 1-based. */
  page: number
  /** Items per page. */
  pageSize: number
}

/** Body of `POST /api/admin/tax-rules` and `PUT /api/admin/tax-rules/{id}`: every field of a rule except its id. */
export interface SaveTaxRulePayload {
  /** Display name of the rule. */
  name: string
  /** ISO 3166-1 alpha-2 country code, or null for the default rule. */
  country: string | null
  /** The region the rule is limited to, or null for the whole country; always null for the default rule. */
  region: string | null
  /** Tax rate in percent, from 0 to 100. */
  ratePercent: number
  /** Whether new invoices use the rule. */
  isEnabled: boolean
  /** The kind of tax the rule charges. */
  type: TaxType
  /** Which clients the rule applies to. */
  appliesTo: TaxRuleAudience
}
