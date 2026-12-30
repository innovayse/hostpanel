<script setup lang="ts">
/**
 * Dialog for creating or editing a product.
 *
 * Shows the product type cards (create mode only), the group selector, the name, slug and
 * package fields, the server group, the description, the SKU, the metadata (a JSON object) and
 * the grace period, a pricing grid with one row per configured currency, and a hidden toggle. A
 * domain product (what a domain order line hangs off) shows none of the hosting fields, the trial, the
 * limits or the pricing grid, because nothing is provisioned on it and the domain price list prices a
 * domain; it is saved with no package or server group and the base currency at zero.
 * Emits `save` with the payload on submit, and `close` on cancel, Escape or a backdrop click. A
 * refused save is toasted by the screen that saves; the API's per-field messages
 * (the `fieldErrors` prop) show under their inputs and go away, through `clearFieldError`, as
 * soon as the operator changes that field. The API is the only validator. While the lists the form
 * is built from load, every field is drawn as a placeholder under its real caption (`UI_FIELD_LOADING`).
 */
import { computed, onMounted, provide, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useFieldErrorClear } from '@/composables/useFieldErrorClear'
import TrialReminderDays from '@/components/settings/TrialReminderDays.vue'
import UiButton from '@/components/ui/UiButton.vue'
import UiCheckbox from '@/components/ui/UiCheckbox.vue'
import UiDialog from '@/components/ui/UiDialog.vue'
import UiField from '@/components/ui/UiField.vue'
import UiForm from '@/components/ui/UiForm.vue'
import UiFormActions from '@/components/ui/UiFormActions.vue'
import UiGrid from '@/components/ui/UiGrid.vue'
import UiInput from '@/components/ui/UiInput.vue'
import UiNumberInput from '@/components/ui/UiNumberInput.vue'
import UiSelect from '@/components/ui/UiSelect.vue'
import UiStack from '@/components/ui/UiStack.vue'
import UiStatusMessage from '@/components/ui/UiStatusMessage.vue'
import UiDataTable from '@/components/ui/UiDataTable.vue'
import UiTableBody from '@/components/ui/UiTableBody.vue'
import UiTableCell from '@/components/ui/UiTableCell.vue'
import UiTableHead from '@/components/ui/UiTableHead.vue'
import UiTableHeader from '@/components/ui/UiTableHeader.vue'
import UiTableRow from '@/components/ui/UiTableRow.vue'
import { UI_FIELD_LOADING, UiTableDensity } from '@/utils/ui/injection'
import { UiCardRole, UiColumnSize } from '@/utils/ui/table'
import UiText from '@/components/ui/UiText.vue'
import UiTextarea from '@/components/ui/UiTextarea.vue'
import UiToggle from '@/components/ui/UiToggle.vue'
import ProductCertificateFields from '@/components/settings/ProductCertificateFields.vue'
import ProductLicenceFields from '@/components/settings/ProductLicenceFields.vue'
import ProductVirtualServerFields from '@/components/settings/ProductVirtualServerFields.vue'
import { Icon } from '@/lib/icons'
import { useCurrenciesStore } from '@/stores/currencies'
import { useProductTrialStore } from '@/stores/productTrial'
import { supportsReseller } from '@/lib/servers'
import { useServersStore } from '@/stores/servers'
import { PRODUCT_PRICE_CYCLES } from '@/types/product'
import type { CreateProductPayload, Product, ProductGroup, ProductPrice, ProductPriceAmounts, ProductPriceCycle, ProductTrial, ProductTrialDefaults } from '@/types/product'
import { ProductField, ProductStatus, ProductType } from '@/types/productenums'
import { UiButtonType, UiButtonVariant } from '@/utils/ui/button'
import { UiDialogSize } from '@/utils/ui/dialog'
import { UiInputType } from '@/utils/ui/input'
import { UiAlignItems, UiDirection, UiGap, UiJustify } from '@/utils/ui/layout'
import { UiTextSize, UiTextTone } from '@/utils/ui/text'
import { UiTone } from '@/utils/ui/tone'
import { UiActionKind } from '@/utils/ui/actions'

const { t } = useI18n()

/** Billing cycles a domain product carries a price on; the price is zero, as the domain price list prices a domain. */
const DOMAIN_PRODUCT_CYCLES: readonly ProductPriceCycle[] = ['monthly', 'annual']

/** The one cycle a product bought once is priced on. */
const ONE_TIME_PRICE_CYCLES: readonly ProductPriceCycle[] = ['monthly']

/** Grace period a new product starts with, the same default the API applies. */
const DEFAULT_GRACE_PERIOD_DAYS = 7

/** Servers store: owns the server groups the product can be assigned to. */
const serversStore = useServersStore()

/** Currencies store: owns the configured currencies the pricing grid has a row for. */
const currenciesStore = useCurrenciesStore()

/** Props for ProductFormModal. */
const props = withDefaults(defineProps<{
  /** Product to edit, or null when creating a new product. */
  product: Product | null
  /** Available product groups for the group dropdown. */
  groups: ProductGroup[]
  /** True while the save request is in flight. */
  saving: boolean
  /** The API's messages for the last refused save, keyed by field name (`sku`, `metadata`, `gracePeriodDays`). */
  fieldErrors?: Record<string, string>
}>(), {
  /**
   * Default for the field errors.
   *
   * @returns No messages.
   */
  fieldErrors: () => ({}),
})

const emit = defineEmits<{
  /** Emitted when the user submits a valid form. */
  save: [payload: CreateProductPayload]
  /** Emitted when the user closes or cancels the dialog. */
  close: []
  /** Emitted when the operator changes a field the API refused, so its message can be dropped. */
  clearFieldError: [field: string]
}>()

/**
 * One pricing row per configured currency, keyed by ISO 4217 code: whether the product is sold in
 * the currency, and one amount per billing cycle (meaningless while the row is disabled). A blank
 * cycle (`null`) is not sold; zero is a real free price, which a free companion product needs.
 */
type PriceRow = { enabled: boolean } & ProductPriceAmounts

/**
 * Builds a row with every cycle blank (not sold).
 *
 * @param enabled - Whether the product is sold in the currency.
 * @returns The row.
 */
const emptyPriceRow = (enabled: boolean): PriceRow => ({
  enabled,
  ...(Object.fromEntries(PRODUCT_PRICE_CYCLES.map((cycle) => [cycle, null])) as ProductPriceAmounts),
})

/** Whether the dialog is in edit mode (a product was provided). */
const isEditMode = computed<boolean>(() => props.product !== null)

/** The product types offered as cards in create mode, with their icon and label. */
const productTypes = computed(() => [
  { value: ProductType.SharedHosting, label: t('settings.productForm.sharedHosting'), icon: Icon.Rack },
  { value: ProductType.Vps, label: t('settings.productForm.vps'), icon: Icon.Cloud },
  { value: ProductType.Dedicated, label: t('settings.productForm.dedicated'), icon: Icon.Dedicated },
  { value: ProductType.Email, label: t('settings.productForm.email'), icon: Icon.Mail },
  { value: ProductType.Domain, label: t('settings.productForm.domain'), icon: Icon.Globe },
  { value: ProductType.Addon, label: t('settings.productForm.addon'), icon: Icon.Puzzle },
  { value: ProductType.Backup, label: t('settings.productForm.backup'), icon: Icon.Archive },
  { value: ProductType.Digital, label: t('settings.productForm.digital'), icon: Icon.Download },
  { value: ProductType.Licence, label: t('settings.productForm.licence'), icon: Icon.Key },
  { value: ProductType.Ssl, label: t('settings.productForm.certificate'), icon: Icon.ShieldCheck },
  { value: ProductType.Other, label: t('settings.productForm.other'), icon: Icon.Box },
])

/** Selected product type. */
const type = ref<string>(ProductType.SharedHosting)

/**
 * Whether the product is the one a domain order line hangs off. Nothing is provisioned on it, so the
 * hosting fields, the trial and the pricing grid do not apply, and the domain price list prices a domain.
 */
const isDomain = computed<boolean>(() => type.value === ProductType.Domain)

/** A plugin's one-off offer: bought once, so it has one price, no trial and no grace period after a renewal. */
const isOneTime = computed<boolean>(() => props.product?.isOneTime === true)

/** The price columns of the grid; a one-off offer keeps its single price under the monthly cycle. */
const priceCycles = computed<readonly ProductPriceCycle[]>(() => (isOneTime.value ? ONE_TIME_PRICE_CYCLES : PRODUCT_PRICE_CYCLES))

/** Whether the product is a licence: it names a vendor product, and has no package, image or location. */
const isLicence = computed<boolean>(() => type.value === ProductType.Licence)

/** Whether the product is a TLS certificate: its package name is the authority's product id, and it has no image or location. */
const isCertificate = computed<boolean>(() => type.value === ProductType.Ssl)

/** Selected product group ID. */
const groupId = ref(0)

/** Product name input value. */
const name = ref('')

/** URL slug input value. */
const slug = ref('')

/** Hosting package name input value. */
const packageName = ref('')

/** Id of the image a virtual server is created from; empty for none. */
const imageId = ref('')

/** Ids of the images a client may rebuild from; empty allows every image the platform lists. */
const rebuildImageIds = ref<string[]>([])

/** Ids of the locations a virtual server may be created in: none for the platform's default, one fixed, more for the client to choose. */
const locationIds = ref<string[]>([])

/** Id of the vendor product a licence product sells; empty for none. */
const licenceProductId = ref('')

/** The certificate authority account (CA server) a certificate product orders on; null while none is chosen. */
const certificateServerId = ref<number | null>(null)

/** Whether the user has manually edited the slug field. */
const slugManuallyEdited = ref(false)

/** Product description textarea value. */
const description = ref('')

/** Pricing grid rows, one per configured currency, keyed by ISO 4217 code. */
const priceRows = ref<Record<string, PriceRow>>({})

/** Selected server group ID, or null for no group. */
const serverGroupId = ref<number | null>(null)

/** Whether the product is hidden (maps to Inactive status). */
const isHidden = ref(false)

/** Whether the product is the group's recommended plan. */
const isFeatured = ref(false)

/** Whether the product is an electronic service for VAT. */
const isDigitalService = ref(false)

/** Position inside the group, lowest first. */
const sortOrder = ref(0)

/** SKU input value; an empty text means the product has none. */
const sku = ref('')

/** Metadata textarea value: JSON object text, or empty for none. */
const metadata = ref('')

/** Grace period in days. */
const gracePeriodDays = ref(DEFAULT_GRACE_PERIOD_DAYS)

/** Cap on live services of the product; empty or 0 means unlimited. */
const maxActiveServices = ref<number | null>(null)

/** Whether a client may hold only one live service of the product. */
const onePerClient = ref(false)

/** Panel options textarea value: one `key=value` per line, handed to the provisioning panel's plugin. */
const panelOptions = ref('')

/** Whether a client may reinstall a service of the product from the client area. */
const clientMayReinstall = ref(false)

/** Whether a service of the product is provisioned as a reseller account. */
const provisionAsReseller = ref(false)

/** Whether a client may cut the power of a virtual server of the product at once, without a guest shutdown. */
const allowClientForcePowerOff = ref(false)

/**
 * Writes panel options as the textarea shows them, one `key=value` per line in key order.
 * @param options - The options by key, or null for none.
 * @returns The textarea text.
 */
const formatPanelOptions = (options: Record<string, string> | null): string => {
  return Object.entries(options ?? {})
    .sort(([left], [right]) => (left < right ? -1 : left > right ? 1 : 0))
    .map(([key, value]) => `${key}=${value}`)
    .join('\n')
}

/**
 * Reads the textarea into options: a line without `=` or with an empty key is skipped, the value is the rest of the line
 * after the first `=`; the API checks the keys and values and answers a field error for one it refuses.
 * @param text - The textarea text.
 * @returns The options by key.
 */
const parsePanelOptions = (text: string): Record<string, string> => {
  const options: Record<string, string> = {}
  for (const line of text.split('\n')) {
    const at = line.indexOf('=')
    const key = at > 0 ? line.slice(0, at).trim() : ''
    if (key) {
      options[key] = line.slice(at + 1).trim()
    }
  }
  return options
}
/** Whether the product is offered as a free trial. */
const trialEnabled = ref(false)

/** Trial length in days. */
const trialDays = ref<number | null>(null)

/** Whether the trial turns into a paid service at its end. */
const trialAutoConvert = ref(true)

/** Reminder days, in days before the end of the trial. */
const trialReminders = ref<number[]>([])
/** Whether a number typed in the reminder field is not a reminder yet: refused, so saving would drop it. */
const trialReminderPending = ref(false)

/** Days the invoice of a converted trial may stay unpaid. */
const trialGracePeriodDays = ref<number | null>(null)

/** Defaults and limits of the trial settings, read from the API; null until loaded or when the read failed. */
const trialDefaults = ref<ProductTrialDefaults | null>(null)

/** The form's own message about the trial settings, null when they are acceptable. */
const trialMessage = ref<string | null>(null)

/** Product trial store: owns the read of the trial defaults; a failed read leaves the trial fields empty. */
const productTrialStore = useProductTrialStore()

/** Fills the trial fields of a new product from the API's defaults; leaves them empty when none were loaded. */
const applyTrialDefaults = (): void => {
  const d = trialDefaults.value
  trialDays.value = d?.days ?? null
  trialAutoConvert.value = d?.autoConvert ?? true
  trialReminders.value = [...(d?.reminderDays ?? [])]
  trialGracePeriodDays.value = d?.gracePeriodDays ?? null
}

/** Available server groups (owned by the servers store). */
const serverGroups = computed(() => serversStore.groups)

/** The servers of the chosen server group, whose platform offers the plans and images; empty when no group is chosen. */
const groupServers = computed(() => serverGroups.value.find((g) => g.id === serverGroupId.value)?.servers ?? [])

/** Whether the panel behind the chosen server group has plugins that declare reseller support; the reseller choice is shown only then. */
const resellerAvailable = computed(() => supportsReseller(groupServers.value, serversStore.moduleOptions))

/**
 * Rebuilds the pricing rows from the configured currencies and, when editing, the product's
 * existing prices. The base currency's row is always enabled.
 *
 * @param existingPrices - The product's stored prices, or undefined when creating.
 */
const resetPriceRows = (existingPrices?: ProductPrice[]): void => {
  const rows: Record<string, PriceRow> = {}
  for (const currency of currenciesStore.enabledCurrencies) {
    const existing = existingPrices?.find((p) => p.currencyCode === currency.code)
    const row = emptyPriceRow(currency.isBase || existing !== undefined)
    for (const cycle of PRODUCT_PRICE_CYCLES) {
      row[cycle] = existing?.[cycle] ?? null
    }
    rows[currency.code] = row
  }
  priceRows.value = rows
}

/** True while the server groups, the currencies and the trial defaults are being read; every field draws as a placeholder meanwhile. */
const loading = ref(true)

provide(UI_FIELD_LOADING, loading)

/** Fetches the available server groups, the module options and the configured currencies on mount. */
onMounted(async () => {
  // The module options tell a plugin server, which may stand for a virtual server platform, from a panel one.
  await Promise.all([serversStore.fetchGroups(), serversStore.moduleOptions.length === 0 ? serversStore.fetchModuleOptions() : Promise.resolve()])
  if (currenciesStore.currencies.length === 0) {
    await currenciesStore.fetchAll()
  }
  trialDefaults.value = await productTrialStore.fetchDefaults()
  if (trialDefaults.value !== null && props.product === null) {
    applyTrialDefaults()
  }
  resetPriceRows(props.product?.prices)
  loading.value = false
})

/**
 * Initializes or resets the fields based on the product prop: populated from the product when
 * editing, default and empty when creating.
 */
watch(() => props.product, (p) => {
  if (p) {
    type.value = p.type
    groupId.value = p.groupId
    name.value = p.name
    slug.value = p.slug ?? ''
    slugManuallyEdited.value = true
    packageName.value = p.packageName ?? ''
    imageId.value = p.imageId ?? ''
    rebuildImageIds.value = [...p.rebuildImageIds]
    locationIds.value = [...p.locationIds]
    licenceProductId.value = p.licenceProductId ?? ''
    certificateServerId.value = p.certificateServerId ?? null
    description.value = p.description ?? ''
    serverGroupId.value = p.serverGroupId ?? null
    isHidden.value = p.status === ProductStatus.Inactive
    isFeatured.value = p.isFeatured
    isDigitalService.value = p.isDigitalService
    sortOrder.value = p.sortOrder
    sku.value = p.sku ?? ''
    metadata.value = p.metadata ?? ''
    gracePeriodDays.value = p.gracePeriodDays
    maxActiveServices.value = p.maxActiveServices
    onePerClient.value = p.onePerClient
    panelOptions.value = formatPanelOptions(p.panelOptions)
    clientMayReinstall.value = p.clientMayReinstall
    provisionAsReseller.value = p.provisionAsReseller
    allowClientForcePowerOff.value = p.allowClientForcePowerOff
    trialEnabled.value = p.trial.enabled
    trialDays.value = p.trial.days
    trialAutoConvert.value = p.trial.autoConvert
    trialReminders.value = [...p.trial.reminderDays]
    trialGracePeriodDays.value = p.trial.gracePeriodDays
    resetPriceRows(p.prices)
  } else {
    type.value = ProductType.SharedHosting
    groupId.value = props.groups[0]?.id ?? 0
    name.value = ''
    slug.value = ''
    slugManuallyEdited.value = false
    packageName.value = ''
    imageId.value = ''
    rebuildImageIds.value = []
    locationIds.value = []
    licenceProductId.value = ''
    certificateServerId.value = null
    description.value = ''
    serverGroupId.value = null
    isHidden.value = false
    isFeatured.value = false
    isDigitalService.value = false
    sortOrder.value = 0
    sku.value = ''
    metadata.value = ''
    gracePeriodDays.value = DEFAULT_GRACE_PERIOD_DAYS
    maxActiveServices.value = null
    onePerClient.value = false
    panelOptions.value = ''
    clientMayReinstall.value = false
    provisionAsReseller.value = false
    allowClientForcePowerOff.value = false
    trialEnabled.value = false
    applyTrialDefaults()
    resetPriceRows()
  }
}, { immediate: true })

/** Configured currencies with a pricing row, base first. */
const currencyRows = computed(() =>
  [...currenciesStore.enabledCurrencies].sort((a, b) => {
    if (a.isBase === b.isBase) {
      return 0
    }
    return a.isBase ? -1 : 1
  }),
)

/**
 * Returns the pricing row for a currency code, creating a blank one if {@link resetPriceRows} has
 * not run for it yet: every code in {@link currencyRows} is populated on mount and on every
 * product change, so this is a defensive default rather than a path the UI normally takes.
 *
 * @param code - ISO 4217 currency code.
 * @returns The row to bind the grid's inputs to.
 */
const rowFor = (code: string): PriceRow => {
  const existing = priceRows.value[code]
  if (existing) {
    return existing
  }
  const blank = emptyPriceRow(false)
  priceRows.value[code] = blank
  return blank
}

/** Options of the group dropdown. */
const groupOptions = computed(() => props.groups.map((g) => ({ value: g.id, label: g.name })))

/** Options of the server group dropdown, with a "None" option; 0 stands for no server group. */
const serverGroupOptions = computed(() => [
  { value: 0, label: t('settings.productForm.noneAutoSelectByModule') },
  ...serverGroups.value.map((g) => ({ value: g.id, label: g.name })),
])

/** Maps between the nullable server group id and the numeric model of the dropdown (0 = none). */
const serverGroupModel = computed<number>({
  /**
   * The dropdown's value for the current server group.
   *
   * @returns The group id, 0 when there is none.
   */
  get: () => serverGroupId.value ?? 0,
  /**
   * Stores the dropdown's pick.
   *
   * @param v - The chosen group id, 0 for none.
   */
  set: (v: number) => {
    serverGroupId.value = v === 0 ? null : v
  },
})

/**
 * Auto-generates the slug from the product name, until the user edits the slug by hand: lower
 * case, spaces to hyphens, everything else that is not a letter, digit or hyphen dropped.
 */
watch(name, (newName) => {
  if (!slugManuallyEdited.value) {
    slug.value = newName
      .toLowerCase()
      .replace(/\s+/g, '-')
      .replace(/[^a-z0-9-]/g, '')
  }
})

/**
 * Takes over the slug from the name once the user types in the slug field.
 *
 * @param value - The new slug text.
 */
const handleSlugInput = (value: string): void => {
  slug.value = value
  slugManuallyEdited.value = true
}

/**
 * Builds the `prices` payload from the pricing rows: enabled rows only, a blank cycle sent as
 * `null` and a zero sent as zero (a free cycle, not an unsold one).
 *
 * @returns One entry per enabled currency.
 */
const buildPricesPayload = (): ProductPrice[] =>
  Object.entries(priceRows.value)
    .filter(([, row]) => row.enabled)
    .map(([currencyCode, row]) => ({
      currencyCode,
      ...(Object.fromEntries(PRODUCT_PRICE_CYCLES.map((cycle) => [cycle, row[cycle] ?? null])) as ProductPriceAmounts),
    }))

/**
 * Builds the `prices` payload of a domain product: the base currency alone, with the monthly and annual
 * cycles at zero and the rest not sold. A domain is priced by the domain price list, never by the product.
 *
 * @returns One entry for the base currency, or none when no base currency is configured.
 */
const buildDomainPricesPayload = (): ProductPrice[] => {
  const base = currenciesStore.enabledCurrencies.find((currency) => currency.isBase)
  if (!base) {
    return []
  }
  return [{
    currencyCode: base.code,
    ...(Object.fromEntries(
      PRODUCT_PRICE_CYCLES.map((cycle) => [cycle, DOMAIN_PRODUCT_CYCLES.includes(cycle) ? 0 : null]),
    ) as ProductPriceAmounts),
  }]
}

/**
 * Checks the trial fields against the same rules the API applies: the length and grace period inside their ranges,
 * and each reminder day a distinct whole number before the end of the trial, at most the allowed count.
 *
 * @returns The message to show, or null when the fields are acceptable.
 */
const validateTrial = (): string | null => {
  const reminders = trialReminders.value
  const d = trialDefaults.value
  const days = trialDays.value
  const grace = trialGracePeriodDays.value
  /**
   * Tells whether a value is a whole number inside a range.
   *
   * @param value - The value to test.
   * @param min - Lowest accepted value.
   * @param max - Highest accepted value.
   * @returns True when accepted.
   */
  const range = (value: number | null, min: number, max: number): boolean =>
    value !== null && Number.isInteger(value) && value >= min && value <= max
  const daysOk = range(days, d?.minDays ?? 1, d?.maxDays ?? Number.MAX_SAFE_INTEGER)
  const graceOk = range(grace, d?.minGracePeriodDays ?? 0, d?.maxGracePeriodDays ?? Number.MAX_SAFE_INTEGER)
  const remindersOk = daysOk
    && !(trialEnabled.value && trialReminderPending.value)
    && new Set(reminders).size === reminders.length
    && reminders.length <= (d?.maxReminders ?? Number.MAX_SAFE_INTEGER)
    && reminders.every((day) => day >= 1 && day < (days ?? 0))
  if (daysOk && graceOk && remindersOk) {
    return null
  }
  return t('settings.productForm.trialInvalid', {
    minDays: d?.minDays ?? 1,
    maxDays: d?.maxDays ?? '',
    minGrace: d?.minGracePeriodDays ?? 0,
    maxGrace: d?.maxGracePeriodDays ?? '',
    maxReminders: d?.maxReminders ?? '',
  })
}

/**
 * Builds the `trial` payload from the trial fields. While the trial is off, fields that are not acceptable are not
 * sent: the stored settings (or the defaults, for a new product) are kept and only the switch is sent.
 *
 * @returns The settings as the API takes them, or undefined when there is nothing valid to send.
 */
const buildTrialPayload = (): ProductTrial | undefined => {
  if (validateTrial() === null) {
    return {
      enabled: trialEnabled.value,
      days: trialDays.value ?? 0,
      autoConvert: trialAutoConvert.value,
      reminderDays: [...trialReminders.value],
      gracePeriodDays: trialGracePeriodDays.value ?? 0,
    }
  }
  const fallback = props.product?.trial ?? (trialDefaults.value
    ? {
        enabled: false,
        days: trialDefaults.value.days,
        autoConvert: trialDefaults.value.autoConvert,
        reminderDays: trialDefaults.value.reminderDays,
        gracePeriodDays: trialDefaults.value.gracePeriodDays,
      }
    : undefined)
  return fallback ? { ...fallback, enabled: false } : undefined
}

/** Drops the API's message of each field as soon as the operator edits that field. */
useFieldErrorClear(
  () => props.fieldErrors,
  (field) => emit('clearFieldError', field),
  [
    [ProductField.Sku, sku],
    [ProductField.Metadata, metadata],
    [ProductField.GracePeriodDays, gracePeriodDays],
    [ProductField.MaxActiveServices, maxActiveServices],
    [ProductField.Trial, trialEnabled],
    [ProductField.Trial, trialDays],
    [ProductField.Trial, trialAutoConvert],
    [ProductField.Trial, trialReminders],
    [ProductField.Trial, trialGracePeriodDays],
    [ProductField.PanelOptions, panelOptions],
    [ProductField.ProvisionAsReseller, provisionAsReseller],
  ],
)

watch([trialEnabled, trialDays, trialAutoConvert, trialReminders, trialGracePeriodDays], () => {
  trialMessage.value = null
})

/**
 * Submits the form by emitting the save event with the current field values. A domain product sends no
 * package, server group, limits or trial and a zero price. The SKU and
 * metadata are always sent, empty text included, because on update an empty string clears the
 * stored value while an omitted one keeps it.
 */
const handleSubmit = (): void => {
  if (!isDomain.value && trialEnabled.value) {
    const message = validateTrial()
    if (message !== null) {
      trialMessage.value = message
      return
    }
  }
  /** The fields every product type sends the same way. */
  const shared = {
    groupId: groupId.value,
    name: name.value,
    description: description.value || null,
    website: null,
    slug: slug.value || null,
    type: type.value,
    sortOrder: Math.max(0, Math.trunc(Number(sortOrder.value)) || 0),
    sku: sku.value.trim(),
    metadata: metadata.value.trim(),
    isHidden: isHidden.value,
    isDigitalService: isDigitalService.value,
  }
  if (isDomain.value) {
    // Nothing is provisioned on a domain product: no package, server group, limits or trial, and a zero price.
    emit('save', {
      ...shared,
      packageName: null,
      prices: buildDomainPricesPayload(),
      serverGroupId: null,
      isFeatured: false,
      maxActiveServices: 0,
      onePerClient: false,
    })
    return
  }
  if (isLicence.value) {
    // A licence has no package, image or location: it names a vendor product instead.
    emit('save', {
      ...shared,
      packageName: null,
      licenceProductId: licenceProductId.value.trim(),
      prices: buildPricesPayload(),
      serverGroupId: serverGroupId.value || null,
      isFeatured: isFeatured.value,
      gracePeriodDays: Number(gracePeriodDays.value),
      maxActiveServices: Math.max(0, Math.trunc(Number(maxActiveServices.value)) || 0),
      onePerClient: onePerClient.value,
      trial: buildTrialPayload(),
    })
    return
  }
  if (isCertificate.value) {
    // A certificate has no image or location: its package name is the authority's product id.
    emit('save', {
      ...shared,
      packageName: packageName.value.trim() || null,
      certificateServerId: certificateServerId.value,
      prices: buildPricesPayload(),
      serverGroupId: serverGroupId.value || null,
      isFeatured: isFeatured.value,
      gracePeriodDays: Number(gracePeriodDays.value),
      maxActiveServices: Math.max(0, Math.trunc(Number(maxActiveServices.value)) || 0),
      onePerClient: onePerClient.value,
      trial: buildTrialPayload(),
    })
    return
  }
  emit('save', {
    ...shared,
    packageName: packageName.value || null,
    // Always sent: an empty image or list clears what the product stored, so choosing none on update takes effect.
    imageId: imageId.value,
    rebuildImageIds: rebuildImageIds.value,
    locationIds: locationIds.value,
    prices: buildPricesPayload(),
    serverGroupId: serverGroupId.value || null,
    isFeatured: isFeatured.value,
    gracePeriodDays: Number(gracePeriodDays.value),
    // 0 is unlimited: always sent, so clearing the field on update clears the stored cap.
    maxActiveServices: Math.max(0, Math.trunc(Number(maxActiveServices.value)) || 0),
    onePerClient: onePerClient.value,
    // Always sent: an empty map clears the stored options on update.
    panelOptions: parsePanelOptions(panelOptions.value),
    clientMayReinstall: clientMayReinstall.value,
    // Always sent: a group without reseller support leaves it off, so a stale choice never reaches the API.
    provisionAsReseller: resellerAvailable.value && provisionAsReseller.value,
    allowClientForcePowerOff: allowClientForcePowerOff.value,
    trial: buildTrialPayload(),
  })
}
</script>

<template>
  <UiDialog
    :title="isEditMode ? t('settings.productForm.editProduct') : t('settings.productForm.createProduct')"
    :size="UiDialogSize.Lg"
    @close="emit('close')"
  >
    <UiForm stacked data-testid="product-form" @submit="handleSubmit">
      <!-- Product type (create mode only) -->
      <UiField v-if="!isEditMode" :label="t('settings.productForm.productType')">
        <UiGrid :columns="2" :gap="UiGap.Sm" container>
          <UiButton
            v-for="pt in productTypes"
            :key="pt.value"
            :type="UiButtonType.Button"
            :icon="pt.icon"
            :variant="type === pt.value ? UiButtonVariant.Primary : UiButtonVariant.Secondary"
            :aria-pressed="type === pt.value"
            :data-testid="`product-form-type-${pt.value}`"
            @click="type = pt.value"
          >
            {{ pt.label }}
          </UiButton>
        </UiGrid>
      </UiField>

      <UiField :label="t('settings.productForm.productGroup')">
        <UiSelect
          v-model="groupId"
          :options="groupOptions"
          :placeholder="t('settings.productForm.selectAGroup')"
          data-testid="product-form-group"
        />
      </UiField>

      <UiField :label="t('shared.productName')">
        <template #default="{ id }">
          <UiInput
            :id="id"
            v-model="name"
            required
            :type="UiInputType.Text"
            :placeholder="t('settings.productForm.eGStarterHosting')"
            data-testid="product-form-name"
          />
        </template>
      </UiField>

      <UiField :label="t('settings.productForm.slugUrl')" :hint="t('settings.productForm.autoGeneratedFromNameEdit')">
        <template #default="{ id, describedby }">
          <UiInput
            :id="id"
            :model-value="slug"
            :type="UiInputType.Text"
            :aria-describedby="describedby"
            :placeholder="t('settings.productForm.eGStarterHosting2')"
            data-testid="product-form-slug"
            @update:model-value="handleSlugInput"
          />
        </template>
      </UiField>

      <UiField v-if="!isDomain" :label="t('settings.productForm.serverGroup')" :hint="t('settings.productForm.assignToAServerGroup')">
        <UiSelect
          v-model="serverGroupModel"
          :options="serverGroupOptions"
          :placeholder="t('settings.productForm.noneAutoSelectByModule')"
          data-testid="product-form-server-group"
        />
      </UiField>

      <ProductLicenceFields
        v-if="isLicence"
        v-model:licence-product-id="licenceProductId"
        :servers="groupServers"
      />

      <ProductCertificateFields
        v-else-if="isCertificate"
        v-model:package-name="packageName"
        v-model:certificate-server-id="certificateServerId"
        :servers="groupServers"
      />

      <ProductVirtualServerFields
        v-else-if="!isDomain"
        v-model:package-name="packageName"
        v-model:image-id="imageId"
        v-model:rebuild-image-ids="rebuildImageIds"
        v-model:location-ids="locationIds"
        v-model:allow-client-force-power-off="allowClientForcePowerOff"
        :servers="groupServers"
      />

      <UiField :label="t('shared.description')">
        <template #default="{ id }">
          <UiTextarea
            :id="id"
            v-model="description"
            rows="3"
            :placeholder="t('settings.productForm.briefProductDescription')"
            data-testid="product-form-description"
            class="resize-none"
          />
        </template>
      </UiField>

      <UiField :label="t('settings.productForm.sortOrder')" :hint="t('settings.productForm.sortOrderHint')">
        <UiNumberInput
          v-model="sortOrder"
          :min="0"
          :step="1"
          :placeholder="t('settings.productForm.sortOrderPlaceholder')"
          data-testid="product-form-sort-order"
        />
      </UiField>

      <UiField :label="t('settings.productForm.sku')" :hint="t('settings.productForm.skuHint')" :error="props.fieldErrors[ProductField.Sku]">
        <template #default="{ id, invalid, describedby }">
          <UiInput
            :id="id"
            v-model="sku"
            :type="UiInputType.Text"
            :invalid="invalid"
            :aria-describedby="describedby"
            :placeholder="t('settings.productForm.skuPlaceholder')"
            data-testid="product-form-sku"
          />
        </template>
      </UiField>

      <UiField :label="t('settings.productForm.metadata')" :hint="t('settings.productForm.metadataHint')" :error="props.fieldErrors[ProductField.Metadata]">
        <template #default="{ id, invalid, describedby }">
          <UiTextarea
            :id="id"
            v-model="metadata"
            rows="4"
            :invalid="invalid"
            :aria-describedby="describedby"
            :placeholder="t('settings.productForm.metadataPlaceholder')"
            data-testid="product-form-metadata"
            class="resize-none font-mono"
          />
        </template>
      </UiField>

      <UiField v-if="!isDomain && !isOneTime" :label="t('settings.productForm.gracePeriod')" :hint="t('settings.productForm.gracePeriodHint')" :error="props.fieldErrors[ProductField.GracePeriodDays]">
        <UiNumberInput
          v-model="gracePeriodDays"
          :step="1"
          :placeholder="t('settings.productForm.gracePeriodPlaceholder')"
          data-testid="product-form-grace-period"
        />
      </UiField>

      <UiField v-if="!isDomain" :label="t('settings.productForm.maxActiveServices')" :hint="t('settings.productForm.maxActiveServicesHint')" :error="props.fieldErrors[ProductField.MaxActiveServices]">
        <UiNumberInput
          v-model="maxActiveServices"
          nullable
          :min="0"
          :step="1"
          :placeholder="t('settings.productForm.maxActiveServicesPlaceholder')"
          data-testid="product-form-max-active-services"
        />
      </UiField>

      <template v-if="!isDomain && !isOneTime">
        <!-- Free trial -->
        <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :justify="UiJustify.Between">
          <UiStack :gap="UiGap.Xs">
            <UiText :tone="UiTextTone.Primary" :size="UiTextSize.Md">{{ t('settings.productForm.trial') }}</UiText>
            <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('settings.productForm.trialHint') }}</UiText>
          </UiStack>
          <UiToggle v-model="trialEnabled" data-testid="product-form-trial-enabled" />
        </UiStack>

        <template v-if="trialEnabled">
          <UiField :label="t('settings.productForm.trialDays')">
            <UiNumberInput
              v-model="trialDays"
              nullable
              :min="1"
              :step="1"
              :placeholder="t('settings.productForm.trialDaysPlaceholder')"
              data-testid="product-form-trial-days"
            />
          </UiField>

          <UiField :label="t('settings.productForm.trialReminderDays')" :hint="t('settings.productForm.trialReminderDaysHint')">
            <template #default="{ id, describedby }">
              <TrialReminderDays
                :id="id"
                v-model="trialReminders"
                v-model:pending="trialReminderPending"
                :trial-days="trialDays"
                :max="trialDefaults?.maxReminders ?? null"
                :describedby="describedby"
                data-testid="product-form-trial-reminders"
              />
            </template>
          </UiField>

          <UiField :label="t('settings.productForm.trialGracePeriod')" :hint="t('settings.productForm.trialGracePeriodHint')">
            <UiNumberInput
              v-model="trialGracePeriodDays"
              nullable
              :min="0"
              :step="1"
              :placeholder="t('settings.productForm.trialGracePeriodPlaceholder')"
              data-testid="product-form-trial-grace-period"
            />
          </UiField>

          <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :justify="UiJustify.Between">
            <UiStack :gap="UiGap.Xs">
              <UiText :tone="UiTextTone.Primary" :size="UiTextSize.Md">{{ t('settings.productForm.trialAutoConvert') }}</UiText>
              <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('settings.productForm.trialAutoConvertHint') }}</UiText>
            </UiStack>
            <UiToggle v-model="trialAutoConvert" data-testid="product-form-trial-auto-convert" />
          </UiStack>
        </template>

        <UiStatusMessage :message="trialMessage ?? props.fieldErrors[ProductField.Trial] ?? null" :tone="UiTone.Danger" data-testid="product-form-trial-error" />
      </template>

      <!-- Pricing grid -->
      <UiField v-if="!isDomain" :label="t('settings.productForm.pricing')" :hint="isOneTime ? undefined : t('settings.productForm.aBlankCycleLeavesThe')">
        <UiDataTable :density="UiTableDensity.Compact" data-testid="product-form-prices">
          <UiTableHead>
            <UiTableRow>
              <UiTableHeader :size="UiColumnSize.Compact">{{ t('shared.enabled') }}</UiTableHeader>
              <UiTableHeader :size="UiColumnSize.Compact">{{ t('shared.currency') }}</UiTableHeader>
              <UiTableHeader v-for="cycle in priceCycles" :key="cycle" numeric :card-role="UiCardRole.Control">{{ isOneTime ? t('shared.oneTimePrice') : t(`settings.productForm.${cycle}`) }}</UiTableHeader>
            </UiTableRow>
          </UiTableHead>
          <UiTableBody>
            <UiTableRow v-for="currency in currencyRows" :key="currency.code" :data-testid="`product-form-price-${currency.code}`">
              <UiTableCell>
                <UiCheckbox
                  v-if="!currency.isBase"
                  :model-value="rowFor(currency.code).enabled"
                  :aria-label="currency.code"
                  @update:model-value="rowFor(currency.code).enabled = $event"
                />
                <UiText v-else :tone="UiTextTone.Primary" :size="UiTextSize.Xs">{{ t('settings.productForm.base') }}</UiText>
              </UiTableCell>
              <UiTableCell strong>{{ currency.code }}</UiTableCell>
              <UiTableCell v-for="cycle in priceCycles" :key="cycle" numeric>
                <UiNumberInput
                  v-model="rowFor(currency.code)[cycle]"
                  nullable
                  :min="0"
                  :step="0.01"
                  :disabled="!rowFor(currency.code).enabled"
                  placeholder="0.00"
                  :data-testid="`product-form-price-${currency.code}-${cycle}`"
                />
              </UiTableCell>
            </UiTableRow>
          </UiTableBody>
        </UiDataTable>
      </UiField>
      <UiText v-else :tone="UiTextTone.Muted" :size="UiTextSize.Sm" data-testid="product-form-domain-notice">{{ t('settings.productForm.domainPricedByTlds') }}</UiText>

      <!-- Recommended-plan toggle -->
      <UiStack v-if="!isDomain" :direction="UiDirection.Row" :align="UiAlignItems.Center" :justify="UiJustify.Between">
        <UiStack :gap="UiGap.Xs">
          <UiText :tone="UiTextTone.Primary" :size="UiTextSize.Md">{{ t('settings.productForm.featured') }}</UiText>
          <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('settings.productForm.featuredHint') }}</UiText>
        </UiStack>
        <UiToggle v-model="isFeatured" data-testid="product-form-featured" />
      </UiStack>

      <!-- Digital service (VAT) toggle -->
      <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :justify="UiJustify.Between">
        <UiStack :gap="UiGap.Xs">
          <UiText :tone="UiTextTone.Primary" :size="UiTextSize.Md">{{ t('settings.productForm.digitalService') }}</UiText>
          <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('settings.productForm.digitalServiceHint') }}</UiText>
        </UiStack>
        <UiToggle v-model="isDigitalService" data-testid="product-form-digital-service" />
      </UiStack>

      <!-- Hidden toggle -->
      <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :justify="UiJustify.Between">
        <UiStack :gap="UiGap.Xs">
          <UiText :tone="UiTextTone.Primary" :size="UiTextSize.Md">{{ t('shared.hidden') }}</UiText>
          <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('settings.productForm.hideThisProductFromThe') }}</UiText>
        </UiStack>
        <UiToggle v-model="isHidden" data-testid="product-form-hidden" />
      </UiStack>

      <!-- One-per-client toggle -->
      <UiStack v-if="!isDomain" :direction="UiDirection.Row" :align="UiAlignItems.Center" :justify="UiJustify.Between">
        <UiStack :gap="UiGap.Xs">
          <UiText :tone="UiTextTone.Primary" :size="UiTextSize.Md">{{ t('settings.productForm.onePerClient') }}</UiText>
          <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('settings.productForm.onePerClientHint') }}</UiText>
        </UiStack>
        <UiToggle v-model="onePerClient" data-testid="product-form-one-per-client" />
      </UiStack>

      <template v-if="!isDomain && !isLicence && !isCertificate">
        <UiField :label="t('settings.productForm.panelOptions')" :hint="t('settings.productForm.panelOptionsHint')" :error="props.fieldErrors[ProductField.PanelOptions]">
          <template #default="{ id, invalid, describedby }">
            <UiTextarea
              :id="id"
              v-model="panelOptions"
              rows="4"
              :invalid="invalid"
              :aria-describedby="describedby"
              :placeholder="t('settings.productForm.panelOptionsPlaceholder')"
              data-testid="product-form-panel-options"
              class="resize-none font-mono"
            />
          </template>
        </UiField>

        <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :justify="UiJustify.Between">
          <UiStack :gap="UiGap.Xs">
            <UiText :tone="UiTextTone.Primary" :size="UiTextSize.Md">{{ t('settings.productForm.clientMayReinstall') }}</UiText>
            <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('settings.productForm.clientMayReinstallHint') }}</UiText>
          </UiStack>
          <UiToggle v-model="clientMayReinstall" data-testid="product-form-client-may-reinstall" />
        </UiStack>

        <UiField v-if="resellerAvailable" :error="props.fieldErrors[ProductField.ProvisionAsReseller]">
          <UiStack :direction="UiDirection.Row" :align="UiAlignItems.Center" :justify="UiJustify.Between">
            <UiStack :gap="UiGap.Xs">
              <UiText :tone="UiTextTone.Primary" :size="UiTextSize.Md">{{ t('settings.productForm.provisionAsReseller') }}</UiText>
              <UiText :tone="UiTextTone.Muted" :size="UiTextSize.Sm">{{ t('settings.productForm.provisionAsResellerHint') }}</UiText>
            </UiStack>
            <UiToggle v-model="provisionAsReseller" data-testid="product-form-provision-as-reseller" />
          </UiStack>
        </UiField>
      </template>

      <UiFormActions>
        <UiButton :action="UiActionKind.Cancel" :type="UiButtonType.Button" :variant="UiButtonVariant.Secondary" data-testid="product-form-cancel" @click="emit('close')">
          {{ t('shared.cancel') }}
        </UiButton>
        <UiButton :action="UiActionKind.Save" :type="UiButtonType.Submit" :variant="UiButtonVariant.Primary" :loading="saving" data-testid="product-form-save">
          {{ isEditMode ? t('shared.save') : t('settings.productForm.createProduct') }}
        </UiButton>
      </UiFormActions>
    </UiForm>
  </UiDialog>
</template>
