<template>
  <UiStack gap="none" class="rd-page overflow-x-hidden pb-16" data-testid="classic-domains">
    <!-- Hero / search: drifting glow, gradient headline, the search and its live result -->
    <CatalogRdHero
      :eyebrow="$t('rdCatalog.domains.eyebrow')"
      :title="$t('rdCatalog.domains.title')"
      :accent="$t('rdCatalog.domains.titleAccent')"
      :subtitle="$t('rdCatalog.domains.subtitle')"
      testid="classic-domains-hero"
    >
      <UiStack gap="none" class="w-full min-w-0 lg:w-3/4">
        <UiBlock as="span" class="sr-only" data-testid="classic-domains-title">{{ $t('domains.title') }} <UiBlock as="span" class="text-rd-accent">{{ $t('domains.titleHighlight') }}</UiBlock></UiBlock>
        <!-- Tab switcher -->
        <UiStack direction="row" gap="sm" class="mb-4 max-sm:grid max-sm:grid-cols-2">
          <UiButton variant="bare" size="sm" class="rd-btn-brand rounded-full px-4 max-sm:w-full max-sm:justify-center" data-testid="classic-domains-tab-register">
            <Globe :size="14" :stroke-width="2" class="mr-2" />
            {{ $t('domains.tabRegister') }}
          </UiButton>
          <UiButton variant="bare" size="sm" class="rd-chip max-sm:w-full max-sm:justify-center" :to="localePath(SITE_DOMAINS_TRANSFER_PATH)" data-testid="classic-domains-tab-transfer">
            <ArrowLeftRight :size="14" :stroke-width="2" />
            {{ $t('domains.tabTransfer') }}
          </UiButton>
        </UiStack>

        <UiCard tone="bare" padding="sm" class="rd-glass-card shadow-[var(--rd-shadow-3)] transition-shadow focus-within:shadow-[var(--rd-glow)] max-sm:border-0 max-sm:bg-transparent max-sm:p-0 max-sm:shadow-none max-sm:focus-within:shadow-none">
          <UiSearchBar
            v-model="searchQuery"
            :placeholder="$t('domains.placeholder')"
            :loading="searching"
            :button-label="$t('domains.search')"
            @search="searchDomain"
          />
        </UiCard>

        <!-- Popular extensions, one click puts them in the box and searches -->
        <UiStack v-if="popularTlds.length" direction="row" wrap gap="xs" class="mt-4" data-testid="classic-domains-popular">
          <UiButton
            v-for="[ext, tld] in popularTlds"
            :key="ext"
            variant="bare"
            size="sm"
            class="rd-chip !min-h-[30px] !px-3 !text-xs"
            @click="quickSearch(ext)"
          >
            <UiBlock as="span" class="font-bold text-rd-text">.{{ ext }}</UiBlock>
            <UiBlock as="span" class="tabular-nums">{{ formatPrice(priceForYears(tld.register, DEFAULT_YEARS)) }}</UiBlock>
          </UiButton>
        </UiStack>

        <!-- Checking: a shimmering row in the result's shape -->
        <UiCard v-if="searching" tone="bare" padding="md" class="rd-card rd-rise mt-4 sm:mt-6" role="status" data-testid="classic-domains-checking">
          <UiStack direction="row" align="center" gap="md">
            <UiBlock as="span" class="rd-shimmer block h-11 w-11 !rounded-xl" />
            <UiStack gap="xs" class="flex-1">
              <UiBlock as="span" class="rd-shimmer block h-4 w-48" />
              <UiText size="xs" tone="inherit" class="inline-flex items-center gap-2 text-rd-muted">
                <UiBlock as="span" class="rd-typing text-rd-accent" aria-hidden="true"><i /><i /><i /></UiBlock>
                {{ $t('rdCatalog.domains.checking') }}
              </UiText>
            </UiStack>
          </UiStack>
        </UiCard>

        <!-- Availability result -->
        <Transition enter-active-class="rd-pop" mode="out-in">
          <UiStack v-if="result && !searching" :key="result.domain" gap="none" class="mt-4 sm:mt-6" data-testid="classic-domains-result">
            <!-- TLD not supported -->
            <UiCard
              v-if="!isTldSupported"
              tone="bare"
              padding="none"
              class="rd-card p-4 sm:p-5 flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4 !border-rd-warn/50"
              data-testid="classic-domains-unsupported"
            >
              <UiStack direction="row" align="center" gap="md">
                <UiBlock as="span" class="grid h-11 w-11 place-items-center rounded-xl bg-rd-warn/12 text-rd-warn">
                  <AlertCircle :size="22" />
                </UiBlock>
                <UiStack gap="none" class="text-left">
                  <UiText size="inherit" tone="inherit" weight="bold" class="font-display text-lg text-rd-text">{{ result.domain }}</UiText>
                  <UiText size="xs" tone="inherit" weight="medium" class="mt-0.5 text-rd-warn">
                    {{ $t('domains.tldNotSupported') }}
                  </UiText>
                </UiStack>
              </UiStack>
            </UiCard>

            <!-- TLD supported: normal result -->
            <UiCard
              v-else
              tone="bare"
              padding="none"
              class="rd-card relative overflow-hidden p-4 sm:p-5 flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4"
              :class="result.available ? '!border-rd-ok/60 shadow-[0_8px_30px_-12px_var(--rd-ok)]' : '!border-rd-bad/40'"
              data-testid="classic-domains-availability"
            >
              <UiBlock v-if="result.available" as="span" class="rd-grow-x pointer-events-none absolute inset-x-0 top-0 h-1 bg-rd-ok" aria-hidden="true" />
              <UiStack direction="row" align="center" gap="md">
                <UiBlock
as="span"
                  class="grid h-11 w-11 place-items-center rounded-xl"
                  :class="result.available ? 'bg-rd-ok/12 text-rd-ok' : 'bg-rd-bad/10 text-rd-bad'"
                >
                  <CheckCircle v-if="result.available" :size="22" class="rd-pop" />
                  <XCircle v-else :size="22" class="rd-pop" />
                </UiBlock>
                <UiStack gap="none" class="text-left">
                  <UiText size="xs" tone="inherit" weight="semibold" class="rd-eyebrow">
                    {{ result.available ? $t('rdCatalog.domains.availableLead') : $t('rdCatalog.domains.takenLead') }}
                  </UiText>
                  <UiText size="inherit" tone="inherit" weight="bold" class="font-display text-xl text-rd-text">{{ result.domain }}</UiText>
                  <UiText
                    size="xs"
                    :tone="result.available ? 'success' : 'danger'"
                    weight="medium"
                    class="mt-0.5"
                  >
                    {{ result.available ? $t('domains.available') : $t('domains.taken') }}
                  </UiText>
                </UiStack>
              </UiStack>
                <UiStack direction="row" align="center" gap="sm" class="w-full sm:w-auto">
                  <UiText v-if="result.available && canAddDomain(result.domain)" size="inherit" :as="UiTextTag.Span" tone="inherit" weight="bold" class="font-display text-xl tabular-nums text-rd-text">
                    {{ formatPrice(priceForYears(tldPriceEntry(tldPricing, tldOf(result.domain))?.register, DEFAULT_YEARS)) }}
                    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="medium" class="text-rd-faint">{{ $t('rdCatalog.domains.perYear') }}</UiText>
                  </UiText>
                  <UiButton
                    v-if="result.available"
                    :variant="cart.hasDomainItem(result.domain, DomainOrderAction.Register) ? 'secondary' : 'bare'"
                    size="lg"
                    class="flex-1 sm:flex-none rounded-xl px-8"
                    :class="{ 'rd-btn-brand': !cart.hasDomainItem(result.domain, DomainOrderAction.Register) }"
                    :disabled="cart.hasDomainItem(result.domain, DomainOrderAction.Register) || !canAddDomain(result.domain)"
                    data-testid="classic-domains-register"
                    @click="addDomainToCart(result.domain)"
                  >
                    {{ cart.hasDomainItem(result.domain, DomainOrderAction.Register) ? $t('domains.alreadyInCart') : $t('domains.registerNow') }}
                  </UiButton>
                  <UiButton
                    v-else
                    variant="outline"
                    full-width
                    :to="localePath(SITE_DOMAINS_TRANSFER_PATH) + (result?.domain ? `?domain=${result.domain}` : '')"
                    data-testid="classic-domains-transfer"
                  >
                    <ArrowLeftRight :size="15" :stroke-width="2" class="mr-2" />
                    {{ $t('domains.takenTransfer') }}
                  </UiButton>
                </UiStack>
              </UiCard>
            </UiStack>
          </Transition>

          <!-- Search error -->
          <UiAlert v-if="searchError" variant="error" class="rd-rise mt-4 sm:mt-6 text-left" data-testid="classic-domains-error">
            {{ searchError }}
          </UiAlert>
      </UiStack>
    </CatalogRdHero>

    <!-- TLD pricing table -->
    <UiSection :contained="false" padding="md" class="md:py-14">
      <UiContainer>
        <UiStack gap="none">
          <UiScrollReveal class="mb-6 sm:mb-8">
            <UiText :as="UiTextTag.Span" size="xs" tone="inherit" weight="semibold" class="rd-eyebrow block mb-2">{{ $t('domains.pricing.browseByCategory') }}</UiText>
            <UiHeading :level="UiHeadingLevel.H2" size="title" class="font-display !text-2xl !font-bold tracking-tight !text-rd-text md:!text-4xl">{{ $t('rdCatalog.domains.pricesTitle') }}</UiHeading>
          </UiScrollReveal>

          <UiGrid v-if="pricingPending" cols="4" gap="lg" class="py-4" data-testid="classic-domains-loading">
            <UiBlock v-for="i in 8" :key="i" as="span" class="rd-shimmer block h-28 !rounded-2xl" />
          </UiGrid>

          <template v-else-if="tldPricing">
            <!-- Category filter -->
            <UiChipTabs
              v-if="allCategories.length"
              class="mb-6 sm:mb-8"
              :tabs="categoryTabs"
              :model-value="activeCategory ?? ALL_CATEGORY"
              :label="$t('domains.pricing.browseByCategory')"
              testid="classic-domains-categories"
              @update:model-value="chooseCategory"
            />

            <!-- Desktop: table -->
            <UiCard tone="bare" padding="none" class="rd-card rd-rise hidden md:block overflow-hidden shadow-[var(--rd-shadow-2)]">
              <UiTable flush :density="UiTableDensity.Roomy" :columns="5" :empty="!displayedTlds.length" :empty-text="$t('domains.pricing.noResults')">
                <template #head>
                  <UiTableHead>
                    <UiTableRow :hoverable="false" class="bg-rd-surface-2">
                      <UiTableTh class="text-rd-muted">{{ $t('domains.pricing.extension') }}</UiTableTh>
                      <UiTableTh align="center" class="text-rd-muted">{{ $t('domains.pricing.register') }}</UiTableTh>
                      <UiTableTh align="center" class="text-rd-muted">{{ $t('domains.pricing.transfer') }}</UiTableTh>
                      <UiTableTh align="center" class="text-rd-muted">{{ $t('domains.pricing.renew') }}</UiTableTh>
                      <UiTableTh actions />
                    </UiTableRow>
                  </UiTableHead>
                </template>
                <UiTableBody>
                  <UiTableRow v-for="[ext, tld] in displayedTlds" :key="ext" group data-testid="classic-domains-row">
                    <UiTableTd>
                      <UiText size="inherit" :as="UiTextTag.Span" tone="inherit" weight="bold" class="inline-block font-display text-xl text-rd-text transition-all duration-300 group-hover:translate-x-1 group-hover:text-rd-accent">.{{ ext }}</UiText>
                    </UiTableTd>
                    <UiTableTd align="center">
                      <UiText size="inherit" :as="UiTextTag.Span" tone="inherit" weight="semibold" class="block text-lg tabular-nums text-rd-text">{{ formatPrice(priceForYears(tld.register, DEFAULT_YEARS)) }}</UiText>
                      <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="text-rd-muted">{{ $t('domains.pricing.perYear') }}</UiText>
                    </UiTableTd>
                    <UiTableTd align="center">
                      <UiText size="inherit" :as="UiTextTag.Span" tone="inherit" weight="semibold" class="block text-lg tabular-nums text-rd-text">{{ formatPrice(priceForYears(tld.transfer, DEFAULT_YEARS)) }}</UiText>
                      <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="text-rd-muted">{{ $t('domains.pricing.perYear') }}</UiText>
                    </UiTableTd>
                    <UiTableTd align="center">
                      <UiText size="inherit" :as="UiTextTag.Span" tone="inherit" weight="semibold" class="block text-lg tabular-nums text-rd-text">{{ formatPrice(priceForYears(tld.renew, DEFAULT_YEARS)) }}</UiText>
                      <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="text-rd-muted">{{ $t('domains.pricing.perYear') }}</UiText>
                    </UiTableTd>
                    <UiTableTd align="right">
                      <UiButton
                        size="sm"
                        variant="outline"
                        data-testid="classic-domains-quick-search"
                        @click="quickSearch(ext)"
                      >
                        {{ $t('domains.search') }}
                      </UiButton>
                    </UiTableTd>
                  </UiTableRow>
                </UiTableBody>
              </UiTable>
            </UiCard>

            <!-- Mobile: card layout -->
            <UiGrid cols="1" gap="sm" class="md:hidden">
              <UiCard
                v-for="[ext, tld] in displayedTlds"
                :key="ext"
                tone="bare"
                padding="none"
                class="rd-card rd-lift p-4 sm:p-5 group"
                data-testid="classic-domains-card"
              >
                <UiStack direction="row" align="center" justify="between" gap="none" class="mb-4">
                  <UiText size="inherit" :as="UiTextTag.Span" tone="inherit" weight="semibold" class="text-xl text-rd-text">.{{ ext }}</UiText>
                  <Globe :size="16" class="text-rd-muted" />
                </UiStack>

                <UiStack direction="row" gap="xs" class="mb-4 p-3 rounded-lg bg-rd-surface-2 border border-rd-line">
                  <UiStack gap="none" class="flex-1 text-center">
                    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="block mb-1 text-rd-muted">{{ $t('domains.pricing.register') }}</UiText>
                    <UiText :as="UiTextTag.Span" size="sm" tone="inherit" weight="semibold" class="block tabular-nums text-rd-text">{{ formatPrice(priceForYears(tld.register, DEFAULT_YEARS)) }}</UiText>
                  </UiStack>
                  <UiStack gap="none" class="flex-1 text-center border-x border-rd-line">
                    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="block mb-1 text-rd-muted">{{ $t('domains.pricing.transfer') }}</UiText>
                    <UiText :as="UiTextTag.Span" size="sm" tone="inherit" weight="semibold" class="block tabular-nums text-rd-text">{{ formatPrice(priceForYears(tld.transfer, DEFAULT_YEARS)) }}</UiText>
                  </UiStack>
                  <UiStack gap="none" class="flex-1 text-center">
                    <UiText :as="UiTextTag.Span" size="xs" tone="inherit" class="block mb-1 text-rd-muted">{{ $t('domains.pricing.renew') }}</UiText>
                    <UiText :as="UiTextTag.Span" size="sm" tone="inherit" weight="semibold" class="block tabular-nums text-rd-text">{{ formatPrice(priceForYears(tld.renew, DEFAULT_YEARS)) }}</UiText>
                  </UiStack>
                </UiStack>

                <UiButton
                  variant="primary"
                  full-width
                  data-testid="classic-domains-card-search"
                  @click="quickSearch(ext)"
                >
                  {{ $t('domains.pricing.registerNow') }}
                </UiButton>
              </UiCard>

              <UiText v-if="!displayedTlds.length" tone="inherit" class="py-14 text-center text-rd-muted">
                {{ $t('domains.pricing.noResults') }}
              </UiText>
            </UiGrid>
          </template>

          <!-- Promo boxes -->
          <UiGrid cols="2" gap="lg" class="mt-10 sm:mt-14">
            <!-- Add web hosting -->
            <UiCard tone="bare" padding="none" class="rd-promo p-4 sm:p-8 [&_.text-rd-text]:!text-on-brand [&_.text-rd-muted]:!text-on-brand/75 [&_.text-rd-accent]:!text-on-brand" data-testid="classic-domains-promo-hosting">
              <UiStack gap="none" class="items-start">
                <UiStack direction="row" align="center" justify="center" gap="none" class="w-12 h-12 rounded-lg bg-rd-accent-soft mb-4">
                  <Server :size="24" class="text-rd-accent" />
                </UiStack>
                <UiHeading :level="UiHeadingLevel.H3" size="section" class="mb-1 text-xl font-semibold text-rd-text">{{ $t('domains.promoHostingTitle') }}</UiHeading>
                <UiText size="sm" tone="inherit" weight="medium" class="mb-3 text-rd-accent">{{ $t('domains.promoHostingSubtitle') }}</UiText>
                <UiText tone="inherit" class="mb-6 leading-relaxed text-rd-muted">{{ $t('domains.promoHostingDesc') }}</UiText>
                <UiButton
                  :to="localePath(SITE_HOSTING_PATH)"
                  variant="primary"
                  size="lg"
                  class="gap-3 px-8"
                  data-testid="classic-domains-promo-hosting-link"
                >
                  {{ $t('domains.promoHostingBtn') }}
                  <ArrowRight :size="16" />
                </UiButton>
              </UiStack>
            </UiCard>

            <!-- Transfer -->
            <UiCard tone="bare" padding="none" class="rd-card rd-lift rd-gradient-border p-4 sm:p-8" data-testid="classic-domains-promo-transfer">
              <UiStack gap="none" class="items-start h-full">
                <UiStack direction="row" align="center" justify="center" gap="none" class="w-12 h-12 rounded-lg bg-rd-accent-soft mb-4">
                  <ArrowLeftRight :size="24" class="text-rd-accent" />
                </UiStack>
                <UiHeading :level="UiHeadingLevel.H3" size="section" class="mb-1 text-xl font-semibold text-rd-text">{{ $t('domains.promoTransferTitle') }}</UiHeading>
                <UiText tone="inherit" class="mb-6 leading-relaxed flex-1 text-rd-muted">{{ $t('domains.promoTransferDesc') }}</UiText>
                <UiStack gap="none" class="mt-auto items-start">
                  <UiButton
                    :to="localePath(SITE_DOMAINS_TRANSFER_PATH)"
                    variant="outline"
                    size="lg"
                    class="gap-3 px-8"
                    data-testid="classic-domains-promo-transfer-link"
                  >
                    <ArrowLeftRight :size="16" class="mr-2" />
                    {{ $t('domains.promoTransferBtn') }}
                  </UiButton>
                  <UiText size="xs" tone="inherit" class="mt-3 text-rd-muted">{{ $t('domains.promoTransferNote') }}</UiText>
                </UiStack>
              </UiStack>
            </UiCard>
          </UiGrid>
        </UiStack>
      </UiContainer>
    </UiSection>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * ClassicDomains. The classic template's domains page: the availability search with its result,
 * the TLD price table (desktop table, mobile cards) with a category filter, and the two promo
 * boxes.
 *
 * The availability search and the cart actions go through the stores; the price table is read
 * through the catalogue store in the payer's own currency and never converted.
 */
import { DOMAIN_SEARCH_QUERY_PARAM } from '~/constants/domainSearchQuery'
import CatalogRdHero from '~/components/catalog/RdHero.vue'
import { Globe, CheckCircle, XCircle, ArrowLeftRight, Server, ArrowRight, AlertCircle } from 'lucide-vue-next'
import { usePayerAsyncData } from '~/composables/usePayerAsyncData'
import { useCartStore } from '~/stores/cart'
import { useCurrencyStore } from '~/stores/currency'
import { useCatalogStore } from '~/stores/catalog'
import { useDomainsStore } from '~/stores/domains'
import { DomainActionOutcome } from '~/types/domainactionoutcome'
import type { TldPriceEntry } from '~/types/tldpriceentry'
import { formatMoney } from '~/utils/formatMoney'
import { isValidDomainName } from '~/utils/domainName'
import { tldOf } from '~/utils/domainTld'
import { tldPriceEntry } from '~/utils/tldPriceEntry'
import { ONE_YEAR, priceForYears } from '~/utils/tldPeriodPrice'
import { UiHeadingLevel, UiTableDensity, UiTextTag } from '~/utils/ui/enums'
import { DOMAIN_BILLING_CYCLE } from '~/constants/pricingCycle'
import { CartItemType } from '~/types/cartitemtype'
import { DomainOrderAction } from '~/types/domainorderaction'
import type { ChipTab } from '~/types/chiptab'
import { ALL_CATEGORY } from '~/templates/aurora/types/allcategory'
import { tldCategoryLabel, tldCategorySlug } from '~/utils/tldCategory'
import { SITE_DOMAINS_TRANSFER_PATH, SITE_HOSTING_PATH } from '~/constants/siteRoutes'

/** One extension's entry of the price table. */
type TldEntry = TldPriceEntry

/** Registration period, in years, of a quick add and of the one-year price columns. */
const DEFAULT_YEARS = ONE_YEAR

/** Base name used when a quick search starts from an empty search box. */
const FALLBACK_BASE_NAME = 'example'

/** Translate function and the active locale. */
const { t, locale } = useI18n()

/** Prefixes a path with the active locale. */
const localePath = useLocalePath()

/** Current route; `?domain=` pre-fills the search. */
const route = useRoute()

/** Cart store. */
const cart = useCartStore()

/** Domains store: the availability search and the domain product id. */
const domainsStore = useDomainsStore()
domainsStore.reset()

// SEO and structured data live in pages/domains/index.vue so both templates emit
// the same head.

/** The text in the search box. */
const searchQuery = ref(typeof route.query[DOMAIN_SEARCH_QUERY_PARAM] === 'string' ? route.query[DOMAIN_SEARCH_QUERY_PARAM] : '')

/** Whether an availability search is in flight (owned by the store). */
const searching = computed(() => domainsStore.searching)

/** The availability answer (owned by the store). */
const result = computed(() => domainsStore.searchResult)

/** The page's own validation sentence, shown before any request is made. */
const validationError = ref('')

/** The sentence for an add to the cart that could not be done; empty when there is none to show. */
const addError = ref('')

/** The sentence to show: local validation first, else the store's API refusal, else the refusal to add to the cart. */
const searchError = computed(() => validationError.value || domainsStore.searchError || addError.value)

/**
 * Checks domain availability through the store. A name that is not a well-formed domain name is
 * refused at once, with the same rule the API holds, and no request is sent for it.
 */
const searchDomain = async (): Promise<void> => {
  const domain = searchQuery.value.trim()
  if (!domain) {
    return
  }
  validationError.value = ''
  addError.value = ''
  if (!isValidDomainName(domain)) {
    validationError.value = t('domains.invalidDomain')
    return
  }
  const outcome = await domainsStore.checkAvailability(domain)
  if (outcome === DomainActionOutcome.Failed && !domainsStore.searchError) {
    validationError.value = t('domains.checkFailed')
  }
}

/**
 * Currency store. TLD pricing is priced in the payer's own currency, never the page's language.
 */
const currencyStore = useCurrencyStore()

// Auto-search if a domain query param is present (coming from /products)
onMounted(() => {
  currencyStore.init()
  currencyStore.load()

  if (searchQuery.value) {
    searchDomain()
  }
})

/** Catalogue store: the TLD price table, and the product a domain cart line hangs on (read by the domains page). */
const catalogStore = useCatalogStore()

/** The id of the product a domain cart line hangs on; null when the operator sells none. */
const domainProductId = computed(() => catalogStore.domainProductId)

/** The Nuxt instance, kept so a read that starts later still runs inside its context. */
const nuxtApp = useNuxtApp()

// The price table is read in the payer's currency; the read runs again once `payerCode`
// resolves or changes. The read runs inside the Nuxt context, for the reason given on the hosting page.
/** Whether the price table is still loading. */
const { pending: pricingPending } = await usePayerAsyncData('domains:classic-tld-pricing', () => nuxtApp.runWithContext(() => catalogStore.loadTldPricing()), {
  watch: [locale]
})

/** The price table (owned by the catalogue store). */
const tldPricing = computed(() => catalogStore.tldPricing)

/** The category the table is filtered to; null shows every extension. */
const activeCategory = ref<string | null>(null)

/**
 * Performs a quick domain search using the current base name with the given TLD extension.
 *
 * @param ext - TLD extension (e.g. "com", "net").
 */
const quickSearch = (ext: string): void => {
  const base = searchQuery.value.trim().split('.')[0] || FALLBACK_BASE_NAME
  searchQuery.value = `${base}.${ext}`
  nextTick(() => searchDomain())
}

/**
 * Whether a domain can be added to the cart: its TLD has a price table entry. The entry is
 * already converted to the payer's currency by the API, whatever currency the TLD sells in.
 *
 * @param domain - Full domain name.
 * @returns True when the TLD is priced.
 */
const canAddDomain = (domain: string): boolean => {
  return !!tldPriceEntry(tldPricing.value, tldOf(domain))
}

/**
 * Adds a domain registration to the cart.
 *
 * Refuses, and says so in {@link addError}, when there is no domain product (the API's own sentence
 * for it), no payer currency, or the TLD has no registration price for the period. The price is the
 * API's, already converted to the payer's currency. Callers gate the button on {@link canAddDomain}
 * first; this is the second line of defence.
 *
 * @param domain - Full domain name (e.g. "example.com").
 * @param years - Registration period in years.
 */
const addDomainToCart = (domain: string, years: number = DEFAULT_YEARS): void => {
  addError.value = ''
  if (!domainProductId.value) {
    addError.value = catalogStore.domainProductError || t('domains.cannotAdd')
    return
  }

  const tld = tldOf(domain)
  const amount = priceForYears(tldPriceEntry(tldPricing.value, tld)?.register, years)
  if (!currencyStore.payerCode || amount === null) {
    addError.value = t('domains.cannotAdd')
    return
  }

  cart.addItem({
    pid: domainProductId.value,
    name: domain,
    billingcycle: DOMAIN_BILLING_CYCLE,
    cycleLabel: t('domains.years', years),
    amount,
    currency: currencyStore.payerCode,
    domain,
    itemType: CartItemType.Domain,
    domainAction: DomainOrderAction.Register,
    tld,
    years,
  })
}

/**
 * Whether the searched domain's TLD is present and enabled in the pricing data.
 * False when the TLD is not offered by the platform.
 */
const isTldSupported = computed<boolean>(() => {
  if (!result.value) {
    return true
  }
  return !!tldPriceEntry(tldPricing.value, tldOf(result.value.domain))
})

/** Unique TLD categories with their counts, from the pricing data. */
const allCategories = computed(() => {
  if (!tldPricing.value) {
    return []
  }
  const cats = new Map<string, number>()
  for (const tld of tldPricing.value.pricing) {
    for (const cat of (tld.categories ?? [])) {
      cats.set(cat, (cats.get(cat) ?? 0) + 1)
    }
  }
  return Array.from(cats.entries()).map(([name, count]) => ({ name, count }))
})

/** The category chips: "all" first (with the full count), then one per category the data carries. */
const categoryTabs = computed<ChipTab[]>(() => [
  { value: ALL_CATEGORY, label: t('domains.pricing.catAll'), count: totalTldCount.value, testid: 'classic-domains-category-all' },
  ...allCategories.value.map(cat => ({
    value: cat.name,
    label: tldCategoryLabel(cat.name, t),
    count: cat.count,
    testid: `classic-domains-category-${tldCategorySlug(cat.name)}`,
  })),
])

/**
 * Applies a chip choice to the filter.
 *
 * @param value - The chosen category, or the "all" sentinel to show every extension.
 */
const chooseCategory = (value: string): void => {
  activeCategory.value = value === ALL_CATEGORY ? null : value
}

/** How many popular extensions show as quick chips under the search. */
const POPULAR_TLD_COUNT = 6

/** The first priced extensions of the table, as quick-search chips under the search box. */
const popularTlds = computed<Array<[string, TldEntry]>>(() =>
  (tldPricing.value?.pricing ?? [])
    .filter(entry => priceForYears(entry.register, DEFAULT_YEARS) !== null)
    .slice(0, POPULAR_TLD_COUNT)
    .map((entry): [string, TldEntry] => [entry.tld, entry]))

/** How many extensions the table holds before filtering. */
const totalTldCount = computed(() => tldPricing.value?.pricing.length ?? 0)

/** The extensions that pass the category filter, as `[extension, entry]` pairs. */
const displayedTlds = computed<Array<[string, TldEntry]>>(() => {
  if (!tldPricing.value) {
    return []
  }
  const entries = tldPricing.value.pricing.map((entry): [string, TldEntry] => [entry.tld, entry])
  const category = activeCategory.value
  if (!category) {
    return entries
  }
  return entries.filter(([, tld]) => (tld.categories ?? []).includes(category))
})

/**
 * Formats a price with the payer's currency.
 *
 * @param price - The period's price, or null when that period is not offered.
 * @returns Formatted price, or the "not available" label when there is none.
 */
const formatPrice = (price: number | null): string => {
  if (price === null) {
    return t('domains.pricing.notAvailable')
  }
  const code = tldPricing.value?.currency?.code
  return formatMoney(price, currencyStore.moneyCurrencyFor(code))
}
</script>
