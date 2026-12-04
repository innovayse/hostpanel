/**
 * Pinia store for admin settings, email templates, products and product groups.
 *
 * The only caller of `useSettingsApi` and `useUploadApi` for these screens. A refusal is kept as
 * the API's own sentence in `error` or `actionError`, or on the outcome of the call that was refused; no action throws.
 */

import { defineStore } from 'pinia'
import { ref } from 'vue'
import type { Ref } from 'vue'
import { useSettingsApi } from '@/composables/apis/useSettingsApi'
import { useUploadApi } from '@/composables/apis/useUploadApi'
import { errorCode } from '@/lib/errorHandler'
import { DEFAULT_PAGE_SIZE } from '@/lib/limits'
import { dropFieldError, runAction } from '@/lib/runAction'
import { translate } from '@/lib/translate'
import type { ActionResult } from '@/lib/runAction'
import type { EmailTemplate, EmailTemplateContent } from '@/types/emailtemplate'
import type { ContentLanguage } from '@/locales/contentLanguage'
import type {
  CreateProductPayload, PaymentMethodOption, Product, ProductGroup, ProductGroupPayload, ProductListFilters, UpdateProductPayload,
} from '@/types/product'
import { ProductErrorCode, ProductField } from '@/types/productenums'
import type { Setting, SettingSave } from '@/types/setting'
import type { BrandingImageKind, BrandingUploadOutcome } from '@/types/upload'

/** Holds the settings, email templates, products and groups the settings screens show. */
/** The product form field a refusal that comes without a field map belongs under, by the API's error code. */
const productErrorFields: Readonly<Record<string, ProductField>> = {
  [ProductErrorCode.SkuAlreadyInUse]: ProductField.Sku,
  [ProductErrorCode.PanelOptionsInvalid]: ProductField.PanelOptions,
  [ProductErrorCode.ResellerNotSupported]: ProductField.ProvisionAsReseller,
}

export const useSettingsStore = defineStore('settings', () => {
  const api = useSettingsApi()
  const { uploadBrandingImage } = useUploadApi()

  /** System settings list. */
  const settings = ref<Setting[]>([])

  /** Email templates list. */
  const emailTemplates = ref<EmailTemplate[]>([])

  /** Every product, for the screens that choose one (the picker read, not paged). */
  const products = ref<Product[]>([])

  /** The products of the loaded page of the product list screen. */
  const productPage = ref<Product[]>([])

  /** Items per page of the product list; the store owns it so a screen never names it. */
  const productPageSize = ref(DEFAULT_PAGE_SIZE)

  /** Total number of matching products across all pages of the product list. */
  const productTotalCount = ref(0)

  /** Product groups list. */
  const productGroups = ref<ProductGroup[]>([])

  /** The payment methods a checkout offers right now, the choices of the group form; empty until {@link fetchPaymentMethods}. */
  const paymentMethods = ref<PaymentMethodOption[]>([])


  /** True while a list request is in flight. */
  const loading = ref(false)

  /** Sentence for the last failed load or setting update, null when none. */
  const error = ref<string | null>(null)

  /** Sentence for the last failed product create or update, null when none. */
  const actionError = ref<string | null>(null)

  /** The API's per-field messages for the last failed product create or update (`sku`, `metadata`, `gracePeriodDays` and so on), empty when none. */
  const fieldErrors = ref<Record<string, string>>({})

  /**
   * Runs one list request under the loading flag and hands its result to the caller on success.
   *
   * @param task - The request to run.
   * @param assign - Receives the result when the request succeeded.
   * @returns Resolves when the request is over; a refusal is left in `error`.
   */
  const load = async <T>(task: () => Promise<T>, assign: (value: T) => void): Promise<void> => {
    loading.value = true
    const result = await runAction(error, task)
    loading.value = false
    if (result.ok) {
      assign(result.value)
    }
  }

  /**
   * Fetches system settings from the backend.
   *
   * @returns Resolves when the request is over.
   */
  const fetchSettings = (): Promise<void> =>
    load(api.listSettings, (rows) => {
      settings.value = rows
    })

  /**
   * Writes one setting, refreshes the list when it was stored, and keeps a refusal in the given ref.
   *
   * @param id - Setting ID.
   * @param value - New value to store.
   * @param refusal - The ref that receives the API's sentence when the value is refused.
   * @returns True when persisted; false when refused.
   */
  const writeSetting = async (id: number, value: string, refusal: Ref<string | null>): Promise<boolean> => {
    const result = await runAction(refusal, () => api.updateSetting(id, value))
    if (result.ok) {
      await fetchSettings()
    }
    return result.ok
  }

  /**
   * Updates a single setting's value and refreshes the list.
   *
   * The backend exposes update-by-id only and no create, so a key that
   * was never seeded cannot be added from here. The banner shows the API's own sentence: a
   * refused value names what the key does accept, which a fixed "failed to save" would hide.
   *
   * @param id - Setting ID.
   * @param value - New value to store.
   * @returns True when persisted; false when refused (see `actionError`).
   */
  const updateSetting = (id: number, value: string): Promise<boolean> => writeSetting(id, value, actionError)

  /**
   * Persists one setting on behalf of a settings card and reports how it went.
   *
   * It is the one save callback every card is given: it answers rather than swallows, because the
   * caller has to know whether it may drop the operator's text and shows the API's own sentence
   * next to the control. The sentence is that request's own, not the store's shared `actionError`: two
   * fields saved at once each get the answer to their own request, never one another's.
   *
   * @param id - Setting ID.
   * @param value - New value to store.
   * @returns Whether the value was stored, and the API's sentence when it was refused.
   */
  const saveSetting: SettingSave = async (id, value) => {
    /** The API sentence when this save is refused. */
    const refusal = ref<string | null>(null)
    const saved = await writeSetting(id, value, refusal)
    return { saved, error: saved ? null : refusal.value }
  }

  /**
   * Uploads a branding image and returns where it is served from.
   *
   * @param kind - Which branding slot the image is for.
   * @param file - The image file.
   * @returns The stored image's URL, or the API's sentence when refused. The sentence belongs to this request
   * alone (no shared store state), so uploads running side by side for different slots never show one
   * another's refusal.
   */
  const uploadBrandingFile = async (kind: BrandingImageKind, file: File): Promise<BrandingUploadOutcome> => {
    /** The API sentence when this upload is refused. */
    const refusal = ref<string | null>(null)
    /** The refusal details of this upload. */
    const details = ref<Record<string, string>>({})
    const result = await runAction(refusal, async () => (await uploadBrandingImage(kind, file)).url, details)
    if (result.ok) {
      return { url: result.value, error: null }
    }

    // A refusal for too many pixels names the size the image declares (`errors.dimensions`, "WIDTHxHEIGHT"), so the
    // sentence says which image broke the limit and by how much, not only that a limit exists.
    const [width, height] = (details.value.dimensions ?? '').split('x')
    const size = width && height ? ` ${translate('settings.branding.imageSize', { width, height })}` : ''
    return { url: null, error: `${refusal.value ?? ''}${size}` }
  }

  /**
   * Fetches email templates from the backend.
   *
   * @returns Resolves when the request is over.
   */
  const fetchEmailTemplates = (): Promise<void> =>
    load(api.listEmailTemplates, (rows) => {
      emailTemplates.value = rows
    })

  /**
   * Saves one language version of a template: rewrites the stored version, or adds it when the
   * template has none in that language yet, then refreshes the list.
   *
   * @param slug - Template slug.
   * @param language - The version's language.
   * @param existingId - Id of the stored version, null when there is none.
   * @param content - Subject, body and description.
   * @returns True when saved; false when refused (see `actionError`).
   */
  const saveEmailTemplateVersion = async (
    slug: string,
    language: ContentLanguage,
    existingId: number | null,
    content: EmailTemplateContent,
  ): Promise<boolean> => {
    const result = await runAction(actionError, () =>
      existingId === null
        ? api.createEmailTemplate({ slug, language, ...content }).then(() => undefined)
        : api.updateEmailTemplate(existingId, content))
    if (result.ok) {
      await fetchEmailTemplates()
    }
    return result.ok
  }

  /**
   * Fetches every product from the backend (including inactive) into `products`, for the screens that choose one.
   *
   * @returns Resolves when the request is over.
   */
  const fetchProducts = (): Promise<void> =>
    load(api.listProducts, (rows) => {
      products.value = rows
    })

  /**
   * Loads one page of the product list. The page, the search and the filters come from the list's address, so the
   * store keeps no copy of them.
   *
   * @param page - Page to load, 1-based.
   * @param filters - The search text, the group, the type and the status; empty for none.
   * @returns True when loaded; false when refused (see `error`).
   */
  const fetchProductsPage = async (page: number, filters: ProductListFilters = {}): Promise<boolean> => {
    loading.value = true
    const result = await runAction(error, () =>
      api.listProductsPage({ ...filters, page, pageSize: productPageSize.value, search: filters.search?.trim() }),
    )
    loading.value = false
    if (result.ok) {
      productPage.value = result.value.items
      productTotalCount.value = result.value.totalCount
    }
    return result.ok
  }

  /**
   * Fetches all product groups from the backend.
   *
   * @returns Resolves when the request is over.
   */
  const fetchProductGroups = (): Promise<void> =>
    load(api.listProductGroups, (rows) => {
      productGroups.value = rows
    })

  /**
   * Fetches the payment methods a checkout offers right now.
   *
   * @returns Resolves when the request is over.
   */
  const fetchPaymentMethods = (): Promise<void> =>
    load(api.listPaymentMethods, (rows) => {
      paymentMethods.value = rows
    })

  /**
   * Runs one product save under the field-error capture. A taken SKU (409) and a refused panel
   * option (400) answer without a field map, so their sentence is moved onto the `sku` or
   * `panelOptions` field, where the operator is looking, instead of the form-level message.
   *
   * @param task - The create or update request.
   * @returns The outcome of the request; a refusal is left in `actionError` and `fieldErrors`.
   */
  const saveProduct = async <T>(task: () => Promise<T>): Promise<ActionResult<T>> => {
    let field: ProductField | null = null
    const result = await runAction(actionError, async () => {
      try {
        return await task()
      } catch (cause) {
        field = productErrorFields[errorCode(cause) ?? ''] ?? null
        throw cause
      }
    }, fieldErrors)
    if (!result.ok && field !== null && actionError.value !== null) {
      fieldErrors.value = { ...fieldErrors.value, [field]: actionError.value }
      actionError.value = null
    }
    return result
  }

  /**
   * Drops the API's message for one field of the product form, once the operator changed it.
   *
   * @param field - The wire name of the field (`sku`, `metadata`, `gracePeriodDays` and so on).
   * @returns Nothing; the field's message is removed from the shared field errors.
   */
  const clearFieldError = (field: string): void => {
    dropFieldError(fieldErrors, field)
  }

  /**
   * Creates a new product.
   *
   * @param payload - Product creation data.
   * @returns The new product ID, or null when refused (see `actionError` and `fieldErrors`).
   */
  const createProduct = async (payload: CreateProductPayload): Promise<number | null> => {
    const result = await saveProduct(() => api.createProduct(payload))
    return result.ok ? result.value : null
  }

  /**
   * Updates an existing product.
   *
   * @param id - Product ID.
   * @param payload - Updated product data.
   * @returns True when updated; false when refused (see `actionError` and `fieldErrors`).
   */
  const updateProduct = async (id: number, payload: UpdateProductPayload): Promise<boolean> => {
    const result = await saveProduct(() => api.updateProduct(id, payload))
    return result.ok
  }

  /**
   * Creates a product group.
   *
   * @param payload - Group data.
   * @returns The new group id, or null when refused (see `actionError`).
   */
  const createProductGroup = async (payload: ProductGroupPayload): Promise<number | null> => {
    const result = await runAction(actionError, () => api.createProductGroup(payload), fieldErrors)
    return result.ok ? result.value : null
  }

  /**
   * Updates a product group, replacing its name, description and allowed payment methods.
   *
   * @param id - Group ID.
   * @param payload - Updated group data.
   * @returns True when updated; false when refused (see `actionError`).
   */
  const updateProductGroup = async (id: number, payload: ProductGroupPayload): Promise<boolean> => {
    const result = await runAction(actionError, () => api.updateProductGroup(id, payload), fieldErrors)
    return result.ok
  }

  return {
    settings, emailTemplates, products, productPage, productPageSize, productTotalCount, productGroups, paymentMethods, fieldErrors, clearFieldError,
    loading, error, actionError,
    fetchSettings, updateSetting, saveSetting, fetchEmailTemplates, saveEmailTemplateVersion, fetchProducts, fetchProductsPage, fetchProductGroups, fetchPaymentMethods,
    createProduct, updateProduct, createProductGroup, updateProductGroup, uploadBrandingFile,
  }
})
