/**
 * The share card a page gets when it has no image of its own, and the Open Graph and
 * Twitter fields that describe it.
 *
 * One place for the file name and its size, because `useSeo` and the product page both
 * emit it and a crawler that is told the wrong dimensions crops the card.
 *
 * @module utils/shareImage
 */

import { isUploadedBranding } from '~/utils/brandingIcons'

/** Root-relative path of the bundled share card in `public/`. */
export const DEFAULT_SHARE_IMAGE_PATH = '/og-image.jpg'

/** Width of the bundled share card, in pixels. */
export const DEFAULT_SHARE_IMAGE_WIDTH = 1200

/** Height of the bundled share card, in pixels. */
export const DEFAULT_SHARE_IMAGE_HEIGHT = 630

/** Media type of the bundled share card. */
export const DEFAULT_SHARE_IMAGE_TYPE = 'image/jpeg'

/** The `useSeoMeta` fields for one share image. */
export interface ShareImageMeta {
  /** Absolute URL of the image, as Open Graph requires. */
  ogImage: string
  /** Absolute URL of the image for the Twitter card. */
  twitterImage: string
  /** Description of the image for screen readers and crawlers. */
  ogImageAlt: string
  /** Description of the image on the Twitter card. */
  twitterImageAlt: string
  /** Image width in pixels; only known for the bundled card. */
  ogImageWidth?: number
  /** Image height in pixels; only known for the bundled card. */
  ogImageHeight?: number
  /** Image media type; only known for the bundled card. */
  ogImageType?: 'image/jpeg'
}

/**
 * Builds the share-image fields for a page.
 *
 * A page's own image gets only its URL and alt text, because its size and type are not
 * known here; the bundled card also gets its width, height and type.
 *
 * @param baseUrl The configured site URL, without a trailing slash.
 * @param alt Text describing the image.
 * @param image The page's own image path, relative to the site root; omitted for the bundled card.
 * @returns The fields to spread into `useSeoMeta`.
 */
export const shareImageMeta = (baseUrl: string, alt: string, image?: string): ShareImageMeta => {
  if (image) {
    const url = `${baseUrl}${image}`
    return { ogImage: url, twitterImage: url, ogImageAlt: alt, twitterImageAlt: alt }
  }

  const url = `${baseUrl}${DEFAULT_SHARE_IMAGE_PATH}`
  return {
    ogImage: url,
    twitterImage: url,
    ogImageAlt: alt,
    twitterImageAlt: alt,
    ogImageWidth: DEFAULT_SHARE_IMAGE_WIDTH,
    ogImageHeight: DEFAULT_SHARE_IMAGE_HEIGHT,
    ogImageType: DEFAULT_SHARE_IMAGE_TYPE,
  }
}

/** Width of the share cards generated from an uploaded logo, in pixels. */
export const BRAND_SHARE_CARD_WIDTH = 1200

/** Height of the wide share card generated from an uploaded logo, in pixels. */
export const BRAND_SHARE_CARD_HEIGHT = 630

/** Edge of the square share card generated from an uploaded logo, in pixels. */
export const BRAND_SHARE_CARD_SQUARE = 1200

/** One Open Graph image with everything a crawler needs to show it uncropped. */
export interface ShareImageEntry {
  /** Absolute URL of the image. */
  url: string
  /** The same URL, for crawlers that read the HTTPS variant separately. */
  secureUrl: string
  /** Media type. */
  type: 'image/png'
  /** Width in pixels. */
  width: number
  /** Height in pixels. */
  height: number
  /** Description of the image. */
  alt: string
}

/** The `useSeoMeta` fields for the share cards generated from an uploaded logo. */
export interface BrandShareImageMeta {
  /** The wide card first (what most networks pick), then the square one. */
  ogImage: ShareImageEntry[]
  /** Absolute URL of the wide card for the Twitter card. */
  twitterImage: string
  /** Description of the image on the Twitter card. */
  twitterImageAlt: string
}

/**
 * The directory of the share cards the backend drew beside an uploaded logo, or `''`.
 *
 * Every logo upload is stored with `og-image.png` (1200x630) and `og-image-square.png`
 * (1200x1200) next to it. The logo for dark backgrounds is preferred, because the cards drawn
 * from it sit on a dark field like the built-in card; the light logo's cards are the fallback.
 * Only a generated upload directory has those siblings, so a pasted URL or an upload from
 * before the cards existed yields `''` and the page keeps the bundled card.
 *
 * @param logoDark The stored `portal.logo.dark` value; empty when not set.
 * @param logo The stored `portal.logo` value; empty when not set.
 * @returns The directory path ending in `/`, or `''`.
 */
export const brandShareCardDir = (logoDark: string, logo: string): string => {
  const source = [logoDark.trim(), logo.trim()].find(url => isUploadedBranding(url))
  return source ? source.slice(0, source.lastIndexOf('/') + 1) : ''
}

/**
 * Builds the share-image fields for the cards generated from the operator's logo.
 *
 * @param baseUrl The configured site URL, without a trailing slash.
 * @param alt Text describing the image.
 * @param cardDir The directory from {@link brandShareCardDir}.
 * @returns The fields to spread into `useSeoMeta`.
 */
export const brandShareImageMeta = (baseUrl: string, alt: string, cardDir: string): BrandShareImageMeta => {
  const wide = `${baseUrl}${cardDir}og-image.png`
  const square = `${baseUrl}${cardDir}og-image-square.png`
  return {
    ogImage: [
      { url: wide, secureUrl: wide, type: 'image/png', width: BRAND_SHARE_CARD_WIDTH, height: BRAND_SHARE_CARD_HEIGHT, alt },
      { url: square, secureUrl: square, type: 'image/png', width: BRAND_SHARE_CARD_SQUARE, height: BRAND_SHARE_CARD_SQUARE, alt },
    ],
    twitterImage: wide,
    twitterImageAlt: alt,
  }
}
