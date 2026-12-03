/**
 * Address schemes and limits of the operator's contact channel list.
 *
 * @module constants/contactChannel
 */

import { HTTPS_PREFIX } from '~/constants/urlScheme'

/** Scheme prefix of an e-mail link; the address is appended. */
export const MAILTO_PREFIX = 'mailto:'

/** Scheme prefix of a telephone link; the dialable number is appended. */
export const TEL_PREFIX = 'tel:'

/** The only schemes a contact channel address may start with; anything else is dropped, never linked. */
export const CONTACT_CHANNEL_SCHEMES: readonly string[] = [HTTPS_PREFIX, MAILTO_PREFIX, TEL_PREFIX]

/** The most channels the storefront draws; the backend refuses a longer list, this only bounds a stale value. */
export const CONTACT_CHANNEL_MAX_ENTRIES = 10
