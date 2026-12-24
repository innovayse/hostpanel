/**
 * The browser title of a signed-in portal page: "Record | Section | Site name".
 *
 * One shared way for every client page to name itself, built on {@link useSeo} so the title follows
 * the language, the route and a record that arrives after setup. Empty parts are left out, so a
 * title never ends with a bare separator.
 *
 * @module composables/usePortalTitle
 */

import type { MaybeRefOrGetter } from 'vue'
import { detailTitle } from '~/utils/seoTitle'

/**
 * Joins title parts with the site separator, skipping blank ones.
 *
 * @param parts - Record name, section and site name, most specific first.
 * @returns The joined title; `''` when every part is blank.
 */
export const joinTitle = (parts: Array<string | null | undefined>): string =>
  parts
    .map(part => (part ?? '').trim())
    .filter(part => part !== '')
    .reduce((title, part) => (title === '' ? part : detailTitle(title, part)), '')

/**
 * Sets the title of a portal page. Call it in `<script setup>` before the first `await`.
 *
 * @param sectionKey - Locale key of the section name, e.g. `client.invoices.title`.
 * @param record - The record the page shows (invoice number, service domain...), or a getter for it; may be blank while it loads.
 */
export const usePortalTitle = (sectionKey: string, record?: MaybeRefOrGetter<string | null | undefined>): void => {
  const { t } = useI18n()
  const { name: siteName } = useSiteIdentity()

  useSeo(() => ({
    title: joinTitle([toValue(record), t(sectionKey), siteName.value])
  }))
}
