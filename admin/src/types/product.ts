/**
 * A sellable product, the group it sits in, what narrows the product list, and the payloads that create or update one.
 */
import type { ProductStatus, ProductType } from '@/types/productenums'

/** Represents a product/plan available for purchase. */
export interface Product {
  /** Unique product identifier. */
  id: number
  /** Parent product group ID. */
  groupId: number
  /** Product name. */
  name: string
  /** Optional description. */
  description: string | null
  /** Optional website URL. */
  website: string | null
  /** Optional URL-friendly slug. */
  slug: string | null
  /** Optional hosting package name used for provisioning. */
  packageName: string | null
  /** Product type (SharedHosting, Vps, Dedicated, Domain, Ssl, Other). */
  type: string
  /** Current status (Active, Inactive). */
  status: string
  /** Pricing in the caller's currency, one entry per cycle; null when the product has no price for that cycle. */
  pricing: ProductPriceAmounts
  /** Every stored price, one entry per currency the product sells in. */
  prices: ProductPrice[]
  /** Optional FK to the server group for provisioning. */
  serverGroupId: number | null
  /** Whether the product is its group's recommended plan; at most one per group stays featured. */
  isFeatured: boolean
  /** Operator-defined position inside the group, lowest first. */
  sortOrder: number
  /** Stock keeping unit, unique across products; null when the product has none. */
  sku: string | null
  /** Whether the product is bought once and never renewed; only a plugin offer is. */
  isOneTime: boolean
  /** Free-form JSON object text a fulfilment plugin reads; null when the product has none. */
  metadata: string | null
  /** Days a service stays usable after its due date before it is suspended, 0 to 365. */
  gracePeriodDays: number
  /** Whether the product is an electronic service for VAT, taxed at the client's country rate when sold to a consumer in another EU member state. */
  isDigitalService: boolean
  /** How many services of the product may be live at once, counting orders not yet fulfilled; null when unlimited. */
  maxActiveServices: number | null
  /** Whether a client may hold only one live service of the product. */
  onePerClient: boolean
  /** Choices handed to the provisioning panel's plugin with every create, by the keys the plugin documents. */
  panelOptions: Record<string, string> | null
  /** Whether a client may reinstall a service of the product from the client area. */
  clientMayReinstall: boolean
  /** Whether a service of the product is provisioned as a reseller account on the panel instead of an ordinary account. */
  provisionAsReseller: boolean
  /** Whether a client may cut the power of a virtual server of the product at once, without a guest shutdown. */
  allowClientForcePowerOff: boolean
  /** The free-trial settings; the trial is off for a product that has none. */
  trial: ProductTrial
  /** Id of the image a virtual server of the product is created from, as the platform lists it; null when it names none. */
  imageId: string | null
  /** Ids of the images a client may rebuild a virtual server from; empty means every image the platform lists. */
  rebuildImageIds: string[]
  /**
   * Ids of the locations a virtual server of the product may be created in: empty leaves it to the platform's default, one fixes
   * it, more lets the client choose at order time.
   */
  locationIds: string[]
  /** The vendor's product id of a Licence product; null for every other type. */
  licenceProductId: string | null
  /** The certificate authority account (CA server) an Ssl product orders on; null when none is chosen or for every other type. */
  certificateServerId: number | null
}

/** The free-trial settings of a product. */
export interface ProductTrial {
  /** Whether the product is offered as a free trial a client can start without paying. */
  enabled: boolean
  /** How long a trial lasts, in days, 1 to 365. */
  days: number
  /** Whether a trial turns into a paid service at its end; when false the service is ended instead. */
  autoConvert: boolean
  /** The days before the end a reminder is emailed, each before the end of the trial, at most five. */
  reminderDays: number[]
  /** Days the invoice of a converted trial may stay unpaid before the service is ended, 0 to 30. */
  gracePeriodDays: number
}

/** The defaults and limits of the free-trial settings, as the API holds them. */
export interface ProductTrialDefaults {
  /** Trial length a new product starts with, in days. */
  days: number
  /** Whether a new product's trial converts to a paid service at its end. */
  autoConvert: boolean
  /** Reminder days a new product starts with. */
  reminderDays: number[]
  /** Grace period a new product starts with, in days. */
  gracePeriodDays: number
  /** Shortest trial, in days. */
  minDays: number
  /** Longest trial, in days. */
  maxDays: number
  /** Shortest grace period, in days. */
  minGracePeriodDays: number
  /** Longest grace period, in days. */
  maxGracePeriodDays: number
  /** Most reminders a trial may have. */
  maxReminders: number
}

/** What narrows the product list: the search text, the group, the type and the status; each member left out means no narrowing. */
export interface ProductListFilters {
  /** Text the name, SKU or slug must contain; empty for none. */
  search?: string
  /** Keep only the products of this group. */
  groupId?: number
  /** Keep only the products of this type. */
  type?: ProductType
  /** Keep only the products in this status. */
  status?: ProductStatus
}

/** Filter and paging of the product list. */
export interface ProductListQuery extends ProductListFilters {
  /** Page, 1-based. */
  page: number
  /** Items per page. */
  pageSize: number
}

/**
 * The billing cycles a product is priced for, as the keys of its price objects, in the order they
 * are shown. The names are the API's camelCase property names, one per `BillingCycle` member.
 */
export const PRODUCT_PRICE_CYCLES = ['monthly', 'quarterly', 'semiAnnual', 'annual', 'biennial'] as const

/** One of the {@link PRODUCT_PRICE_CYCLES} keys. */
export type ProductPriceCycle = (typeof PRODUCT_PRICE_CYCLES)[number]

/** An amount per billing cycle; null when the product is not sold for that cycle. */
export type ProductPriceAmounts = Record<ProductPriceCycle, number | null>

/** A product's stored prices in one currency. */
export interface ProductPrice extends ProductPriceAmounts {
  /** ISO 4217 alpha code. */
  currencyCode: string
}

/** Represents a product group. */
export interface ProductGroup {
  /** Unique group identifier. */
  id: number
  /** Group display name. */
  name: string
  /** Optional description. */
  description: string | null
  /** Whether this group is publicly visible. */
  isActive: boolean
  /** Number of products in this group. */
  productCount: number
  /** Payment method module ids this group may be paid with; empty when every method on offer is allowed. */
  allowedPaymentMethods: string[]
}

/** One payment method a checkout can offer, as the group form lists it. */
export interface PaymentMethodOption {
  /** Module id the checkout sends back as the order's payment method. */
  module: string
  /** Label the payer sees. */
  displayName: string
}

/** Payload for creating or updating a product group; the update replaces every field. */
export interface ProductGroupPayload {
  /** Group display name. */
  name: string
  /** Optional description. */
  description: string | null
  /** Payment method module ids the group may be paid with; empty allows every method on offer. */
  allowedPaymentMethods: string[]
}

/** Payload for creating a new product. */
export interface CreateProductPayload {
  /** Parent group ID. */
  groupId: number
  /** Product name. */
  name: string
  /** Optional description. */
  description: string | null
  /** Optional website URL. */
  website: string | null
  /** Optional URL slug. */
  slug: string | null
  /** Optional hosting package name. */
  packageName: string | null
  /** Product type. */
  type: string
  /** The product's prices, one entry per currency it sells in; enabled rows only. */
  prices: ProductPrice[]
  /** Optional FK to the server group for provisioning. */
  serverGroupId: number | null
  /** Marks the product as the group's recommended plan; saving it clears the flag on the group's others. */
  isFeatured: boolean
  /** Position inside the group, lowest first; zero or more. */
  sortOrder: number
  /** SKU; an empty string clears the stored one on update, omitted keeps it. */
  sku?: string
  /** Metadata as JSON object text, at most 16 KB; an empty string clears it on update, omitted keeps it. */
  metadata?: string
  /** Grace period in days, 0 to 365; omitted keeps the stored value on update. */
  gracePeriodDays?: number
  /** Hides the product (Inactive status) from the storefront and order form; omitted keeps the stored status on update. */
  isHidden?: boolean
  /** Marks the product as an electronic service for VAT; omitted keeps the stored value on update. */
  isDigitalService?: boolean
  /** Cap on live services; 0 means unlimited, omitted keeps the stored cap on update. */
  maxActiveServices?: number
  /** Allows one live service per client; omitted keeps the stored setting on update. */
  onePerClient?: boolean
  /** Panel options by key; an empty map clears them on update, omitted keeps them. */
  panelOptions?: Record<string, string>
  /** Lets a client reinstall a service of the product; omitted keeps the stored setting on update. */
  clientMayReinstall?: boolean
  /** Provisions a service of the product as a reseller account; omitted keeps the stored setting on update. Refused when the panel behind the server group has no reseller support. */
  provisionAsReseller?: boolean
  /** Lets a client cut the power of a virtual server of the product at once; omitted leaves it off on create. */
  allowClientForcePowerOff?: boolean
  /** The free-trial settings; omitted creates the product with the trial off and the default settings. */
  trial?: ProductTrial
  /** Image a virtual server is created from; an empty string clears it on update, null or omitted keeps it. */
  imageId?: string | null
  /** Images a client may rebuild from; an empty list allows every platform image, omitted keeps the stored list. */
  rebuildImageIds?: string[]
  /** Locations a virtual server may be created in; an empty list leaves it to the platform, omitted keeps the stored list. */
  locationIds?: string[]
  /** The vendor's product id of a Licence product, at most 200 characters; an empty string clears it on update, omitted keeps it. */
  licenceProductId?: string | null
  /** The certificate authority account (CA server) of an Ssl product; omitted or null keeps the stored one on update. */
  certificateServerId?: number | null
}

/** Payload for updating an existing product. */
export interface UpdateProductPayload {
  /** Product name. */
  name: string
  /** Optional description. */
  description: string | null
  /** Optional website URL. */
  website: string | null
  /** Optional URL slug. */
  slug: string | null
  /** Optional hosting package name. */
  packageName: string | null
  /** The product's prices after the update, one entry per currency it sells in; enabled rows only. */
  prices: ProductPrice[]
  /** Optional FK to the server group for provisioning. */
  serverGroupId: number | null
  /** Marks the product as the group's recommended plan; saving it clears the flag on the group's others. */
  isFeatured: boolean
  /** Position inside the group, lowest first; zero or more. */
  sortOrder: number
  /** SKU; an empty string clears the stored one on update, omitted keeps it. */
  sku?: string
  /** Metadata as JSON object text, at most 16 KB; an empty string clears it on update, omitted keeps it. */
  metadata?: string
  /** Grace period in days, 0 to 365; omitted keeps the stored value on update. */
  gracePeriodDays?: number
  /** Hides the product (Inactive status) from the storefront and order form; omitted keeps the stored status on update. */
  isHidden?: boolean
  /** Marks the product as an electronic service for VAT; omitted keeps the stored value on update. */
  isDigitalService?: boolean
  /** Cap on live services; 0 means unlimited, omitted keeps the stored cap on update. */
  maxActiveServices?: number
  /** Allows one live service per client; omitted keeps the stored setting on update. */
  onePerClient?: boolean
  /** Panel options by key; an empty map clears them on update, omitted keeps them. */
  panelOptions?: Record<string, string>
  /** Lets a client reinstall a service of the product; omitted keeps the stored setting on update. */
  clientMayReinstall?: boolean
  /** Provisions a service of the product as a reseller account; omitted keeps the stored setting on update. Refused when the panel behind the server group has no reseller support. */
  provisionAsReseller?: boolean
  /** Lets a client cut the power of a virtual server of the product at once; omitted keeps the stored setting on update. */
  allowClientForcePowerOff?: boolean
  /** The free-trial settings; omitted keeps the stored ones. */
  trial?: ProductTrial
  /** Image a virtual server is created from; an empty string clears it on update, null or omitted keeps it. */
  imageId?: string | null
  /** Images a client may rebuild from; an empty list allows every platform image, omitted keeps the stored list. */
  rebuildImageIds?: string[]
  /** Locations a virtual server may be created in; an empty list leaves it to the platform, omitted keeps the stored list. */
  locationIds?: string[]
  /** The vendor's product id of a Licence product, at most 200 characters; an empty string clears it on update, omitted keeps it. */
  licenceProductId?: string | null
  /** The certificate authority account (CA server) of an Ssl product; omitted or null keeps the stored one on update. */
  certificateServerId?: number | null
}
