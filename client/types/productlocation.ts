/**
 * A location a client may place a virtual server product in, as the platform lists it.
 *
 * @module types/productlocation
 */

/** A location a client may place a virtual server product in, as the platform lists it. */
export interface ProductLocation {
  /** The location id exactly as the platform knows it; sent back on the order line. */
  id: string
  /** The display name the platform gives the location. */
  name: string
  /** ISO 3166-1 alpha-2 country code, or null when the platform does not say. */
  countryCode: string | null
  /** The city, or null when the platform does not say. */
  city: string | null
  /** The plans that can be created there, or null for every plan. */
  availablePlans: string[] | null
}
