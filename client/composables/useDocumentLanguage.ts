/**
 * Sets the `lang` attribute of `<html>` to the active portal language.
 *
 * Called by every root the page can render from: `app.vue` and `error.vue`. Nuxt renders the
 * error page in place of the app, so a language set only in `app.vue` left every error page
 * (a `/ru/...` or `/hy/...` 404 included) announced as English to screen readers and search engines.
 *
 * @module composables/useDocumentLanguage
 */

import { resolveLanguage } from '~/utils/transportLanguage'

/** Binds `<html lang>` to the active locale, narrowed to a portal language. */
export const useDocumentLanguage = (): void => {
  const { locale } = useI18n()
  useHead({
    htmlAttrs: {
      lang: () => resolveLanguage(locale.value)
    }
  })
}
