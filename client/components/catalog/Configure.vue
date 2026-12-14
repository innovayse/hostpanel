<template>
  <UiStack :gap="UiGap.None" class="rd-page relative overflow-hidden py-10 md:py-14" :class="ACCENT_CLASSIC_SCOPE_CLASS" data-testid="configure">
    <UiDecor class="rd-float -right-20 top-10 h-80 w-80 rounded-full bg-rd-accent-soft blur-3xl" />
    <UiContainer class="relative w-full">
      <UiStack :direction="UiDirection.Row" wrap :align="UiCrossAlign.Center" justify="between" :gap="UiGap.Md" class="mb-8">
        <UiLink :to="localePath(SITE_PRODUCTS_PATH)" :tone="UiLinkTone.Muted" :underline="false" class="group inline-flex items-center gap-2 text-sm" testid="configure-back">
          <ArrowLeft :size="16" :stroke-width="2" class="transition-transform group-hover:-translate-x-1" />
          {{ $t('common.backToProducts') }}
        </UiLink>
        <CheckoutOrderSteps v-if="trialDays === null" :current="0" class="w-full sm:w-auto sm:min-w-[560px]" />
      </UiStack>

      <!-- Loading -->
      <UiAsideLayout v-if="pending" data-testid="configure-loading">
        <template #main>
          <UiStack :gap="UiGap.Md">
            <UiSkeleton :shape="UiSkeletonShape.Block" :width="UiSkeletonWidth.Heading" class="rd-shimmer h-8" />
            <UiSkeleton :shape="UiSkeletonShape.Block" class="rd-shimmer h-4" />
            <UiSkeleton :shape="UiSkeletonShape.Block" :width="UiSkeletonWidth.ThreeQuarters" class="rd-shimmer h-4" />
            <UiSkeleton :shape="UiSkeletonShape.Block" class="rd-shimmer mt-6 h-48 rounded-2xl" />
          </UiStack>
        </template>
        <template #aside>
          <UiSkeleton :shape="UiSkeletonShape.Block" class="rd-shimmer h-80 rounded-2xl" />
        </template>
      </UiAsideLayout>

      <!-- Not found -->
      <UiEmptyState v-else-if="!found" :icon="AlertCircle" :title="$t('configure.notFound')" data-testid="configure-missing">
        <UiLink :to="localePath(SITE_PRODUCTS_PATH)" :tone="UiLinkTone.Primary" testid="configure-missing-back">{{ $t('common.backToProducts') }}</UiLink>
      </UiEmptyState>

      <!-- Configure layout -->
      <UiAsideLayout v-else>
        <!-- Product details -->
        <template #main>
          <UiStack :gap="UiGap.Xl">
            <UiBlock as="section" class="rd-hero rd-rise p-4 sm:px-8 sm:py-8">
              <UiBlock as="span" class="rd-grid-bg" aria-hidden="true" />
              <UiStack :direction="UiDirection.Row" :align="UiCrossAlign.Center" :gap="UiGap.Md" class="mb-4">
                <UiAccent v-if="icon && color" :color="color">
                  <UiAccentTile :icon="icon" class="rd-float shadow-accent-lift" />
                </UiAccent>
                <UiStack :gap="UiGap.None">
                  <UiText :size="UiTextSize.Inherit" :tone="UiTextTone.Inherit" class="rd-eyebrow mb-1">{{ groupName }}</UiText>
                  <UiHeading :level="UiHeadingLevel.H1" :size="UiHeadingSize.Bare" class="break-words font-display text-xl font-bold tracking-tight text-rd-text sm:text-3xl md:text-4xl" data-testid="configure-product-name">{{ productName }}</UiHeading>
                </UiStack>
              </UiStack>
              <UiText v-if="description" :tone="UiTextTone.Inherit" class="leading-relaxed text-rd-muted">
                <UiText :as="UiTextTag.Span" :weight="UiTextWeight.Bold" :size="UiTextSize.Inherit" :tone="UiTextTone.Inherit" class="text-rd-text">{{ productName }}</UiText> {{ description }}
              </UiText>
            </UiBlock>

            <!-- Features -->
            <UiCard v-if="features.length > 0" :tone="UiCardTone.Bare" :padding="UiCardPadding.Lg" class="rd-card" data-testid="configure-features">
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Bare" class="rd-eyebrow mb-4">{{ $t('configure.includedFeatures') }}</UiHeading>
              <UiList :list-style="UiListStyle.Plain" class="grid gap-2 sm:grid-cols-2">
                <UiListItem v-for="(feature, index) in features" :key="feature" class="flex items-center gap-2.5 rounded-lg px-2 py-1.5 text-sm text-rd-text animate-reveal-up motion-reduce:animate-none" :class="revealDelay(index * 50)">
                  <UiStack :as="UiStackTag.Span" :direction="UiDirection.Row" :align="UiCrossAlign.Center" justify="center" :gap="UiGap.None" class="h-6 w-6 shrink-0 rounded-full bg-rd-ok/12">
                    <CheckCircle :size="14" :stroke-width="2" class="text-rd-ok" />
                  </UiStack>
                  {{ feature }}
                </UiListItem>
              </UiList>
            </UiCard>

            <!-- Location: only for a product that lets the client choose one -->
            <UiStack v-if="locationsUnavailable || locations.length > 0" :gap="UiGap.None" data-testid="configure-locations">
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Bare" class="rd-eyebrow mb-3">{{ $t('configure.chooseLocation') }}</UiHeading>
              <UiAlert
                v-if="locationsUnavailable"
                :variant="UiAlertVariant.Warning"
                :title="$t('configure.locationsUnavailable')"
                data-testid="configure-locations-unavailable"
              />
              <UiStack v-else :gap="UiGap.Xs">
                <UiCard
                  v-for="location in locations"
                  :key="location.id"
                  :tone="UiCardTone.Bare"
                  :padding="UiCardPadding.Sm"
                  :class="[selectedLocation === location.id ? SELECTED_OPTION : IDLE_OPTION, OPTION_BASE]"
                  :data-testid="`configure-location-${location.id}`"
                  @click="emit('update:selectedLocation', location.id)"
                >
                  <UiRadio
                    name="configure-location"
                    :value="location.id"
                    :model-value="selectedLocation ?? undefined"
                    :label="location.name"
                    @update:model-value="emit('update:selectedLocation', location.id)"
                  />
                  <UiText v-if="location.city || location.countryCode" :as="UiTextTag.Span" :size="UiTextSize.Sm" :tone="UiTextTone.Muted">
                    {{ [location.city, location.countryCode].filter(Boolean).join(', ') }}
                  </UiText>
                </UiCard>
              </UiStack>
            </UiStack>

            <!-- Licence address: only for a licence product, which is bound to the customer's server -->
            <UiStack v-if="requiresLicenceBinding" :gap="UiGap.None" data-testid="configure-licence">
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Bare" class="rd-eyebrow mb-3">{{ $t('configure.licenceBinding.title') }}</UiHeading>
              <UiInput
                :model-value="licenceBinding"
                :label="$t('configure.licenceBinding.label')"
                :placeholder="$t('configure.licenceBinding.placeholder')"
                :hint="$t('configure.licenceBinding.help')"
                required
                autocomplete="off"
                testid="configure-licence-binding"
                @update:model-value="emit('update:licenceBinding', String($event))"
              />
            </UiStack>

            <!-- SSH key: only for a virtual server whose platform creates servers only with a key -->
            <UiStack v-if="requiresSshKey" :gap="UiGap.None" data-testid="configure-ssh-key">
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Bare" class="rd-eyebrow mb-3">{{ $t('configure.sshKey.title') }}</UiHeading>
              <UiTextarea
                :model-value="sshPublicKey"
                :label="$t('configure.sshKey.label')"
                :placeholder="$t('configure.sshKey.placeholder')"
                :hint="$t('configure.sshKey.help')"
                :error="sshKeyError"
                :rows="3"
                required
                testid="configure-ssh-public-key"
                @update:model-value="emit('update:sshPublicKey', String($event))"
              />
            </UiStack>

            <!-- Billing cycle: a free trial has none to choose -->
            <UiStack v-if="trialDays === null" :gap="UiGap.None">
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Bare" class="rd-eyebrow mb-3">{{ $t('configure.chooseBillingCycle') }}</UiHeading>
              <UiStack :gap="UiGap.Xs">
                <UiCard
                  v-for="option in cycles"
                  :key="option.cycle"
                  :tone="UiCardTone.Bare"
                  :padding="UiCardPadding.Sm"
                  :class="[selectedCycle === option.cycle ? SELECTED_OPTION : IDLE_OPTION, OPTION_BASE]"
                  :data-testid="`configure-cycle-${option.cycle}`"
                  @click="emit('update:selectedCycle', option.cycle)"
                >
                  <UiRadio
                    name="configure-cycle"
                    :value="option.cycle"
                    :model-value="selectedCycle"
                    :label="option.label"
                    @update:model-value="emit('update:selectedCycle', option.cycle)"
                  />
                  <UiText :as="UiTextTag.Span" :weight="UiTextWeight.Bold" :tone="UiTextTone.Inherit" :class="['font-display', selectedCycle === option.cycle ? 'rd-grad-text' : 'text-rd-text']">{{ option.price }}</UiText>
                </UiCard>
              </UiStack>
            </UiStack>
          </UiStack>
        </template>

        <!-- Order summary -->
        <template #aside>
          <UiCard :tone="UiCardTone.Bare" :padding="UiCardPadding.None" class="rd-card rd-gradient-border rd-rise overflow-hidden shadow-[var(--rd-shadow-3)]" data-testid="configure-summary">
            <UiStack :gap="UiGap.None" class="border-b border-rd-line bg-rd-surface-2 px-4 py-4 sm:px-6">
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Bare" class="font-display text-lg font-bold text-rd-text">{{ $t('configure.orderSummary') }}</UiHeading>
            </UiStack>

            <UiStack :gap="UiGap.Md" class="p-4 sm:p-6">
              <UiStack :gap="UiGap.None">
                <UiText :weight="UiTextWeight.Semibold">{{ productName }}</UiText>
                <UiText :size="UiTextSize.Sm" :tone="UiTextTone.Muted" class="italic">{{ groupName }}</UiText>
              </UiStack>

              <UiStack :gap="UiGap.Xs" class="border-t border-rd-line pt-2">
                <template v-if="trialDays === null">
                  <UiKeyValue :label="productName" :value="selectedPrice" />
                  <UiKeyValue :label="$t('configure.setupFees')" :value="setupFee" />
                  <UiKeyValue :label="selectedCycleLabel" :value="selectedPrice" />
                </template>
                <UiKeyValue v-if="requiresLicenceBinding && licenceBinding.trim() !== ''" :label="$t('configure.licenceBinding.summary')" :value="licenceBinding.trim()" data-testid="configure-summary-licence" />
                <UiKeyValue v-if="requiresSshKey && sshKeyValid" :label="$t('configure.sshKey.summary')" :value="sshKeySummary" data-testid="configure-summary-ssh-key" />
                <UiKeyValue v-if="selectedLocationName" :label="$t('configure.location')" :value="selectedLocationName" data-testid="configure-summary-location" />
              </UiStack>

              <UiStack v-if="trialDays !== null" :gap="UiGap.None" class="border-t border-rd-line pt-3">
                <UiText :weight="UiTextWeight.Bold" :tone="UiTextTone.Inherit" class="rd-grad-text font-display text-xl" data-testid="configure-trial-length">{{ $t('trial.length', { days: trialDays }) }}</UiText>
                <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Muted">{{ $t('trial.nothingDue') }}</UiText>
              </UiStack>

              <UiStack v-else :gap="UiGap.None" class="border-t border-rd-line pt-3">
                <UiText :key="selectedPrice" :as="UiTextTag.Span" :size="UiTextSize.Inherit" :weight="UiTextWeight.Bold" :tone="UiTextTone.Inherit" class="rd-pop rd-grad-text font-display text-xl tracking-tight sm:text-3xl" data-testid="configure-total">{{ selectedPrice }}</UiText>
                <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Muted" class="text-right mt-0.5">{{ $t('configure.totalDueToday') }}</UiText>
              </UiStack>

              <ClientVerifyEmailBanner v-if="needsVerifiedEmail" />
              <UiAlert v-if="trialError" :variant="UiAlertVariant.Error" :title="trialError" data-testid="configure-trial-error" />

              <UiButton
                :variant="UiButtonVariant.Bare"
                :size="UiSize.Lg"
                full-width
                class="rd-btn-brand group rounded-xl font-semibold disabled:opacity-50 disabled:shadow-none"
                :disabled="!canContinue"
                :loading="starting"
                :data-testid="trialDays === null ? 'configure-continue' : 'configure-start-trial'"
                @click="emit('continue')"
              >
                {{ trialDays === null ? $t('common.continue') : $t('trial.cta') }}
                <ArrowRight :size="18" :stroke-width="2.5" class="ml-2 transition-transform group-hover:translate-x-1" />
              </UiButton>
            </UiStack>
          </UiCard>

          <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Subtle" class="mt-4 text-center flex items-center justify-center gap-1.5">
            <HelpCircle :size="13" :stroke-width="2" />
            {{ $t('configure.haveQuestions') }}
            <UiLink :to="localePath(SITE_CONTACT_PATH)" :tone="UiLinkTone.Primary" :underline="false" class="hover:underline" testid="configure-contact">{{ $t('configure.clickHere') }}</UiLink>
          </UiText>
        </template>
      </UiAsideLayout>
    </UiContainer>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * The configure screen of one product: its description and features, the billing-cycle choice and
 * the order summary with the Continue button.
 *
 * Presentational: the page reads the product, formats the prices and owns the cart. This component
 * shows a skeleton while `pending`, a notice when the product was not `found`, and the screen
 * otherwise. A virtual server product that lets the client choose its location lists the locations, and
 * Continue waits for one to be chosen; when they could not be read, Continue stays off with a notice.
 * A licence product asks for the IP address or host name of the server it is bound to, and Continue waits for it.
 */
import { UiAlertVariant, UiButtonVariant, UiCardPadding, UiCardTone, UiCrossAlign, UiDirection, UiGap, UiHeadingLevel, UiHeadingSize, UiLinkTone, UiListStyle, UiSize, UiSkeletonShape, UiSkeletonWidth, UiStackTag, UiTextSize, UiTextTag, UiTextTone, UiTextWeight } from '~/utils/ui/enums'
import { AlertCircle, ArrowLeft, ArrowRight, CheckCircle, HelpCircle } from 'lucide-vue-next'
import type { PricingCycle } from '~/types/pricingcycle'
import type { PricingCycleOption } from '~/types/pricingcycleoption'
import type { ProductLocation } from '~/types/productlocation'
import { isEd25519PublicKey, looksLikePrivateKey, suggestedLabel } from '~/utils/sshKey'
import { SITE_CONTACT_PATH, SITE_PRODUCTS_PATH } from '~/constants/siteRoutes'
import { ACCENT_CLASSIC_SCOPE_CLASS } from '~/utils/ui/accent'
import { revealDelay } from '~/utils/reveal'
import CheckoutOrderSteps from '~/components/checkout/OrderSteps.vue'

/** Shape and motion shared by every choosable option card (a location, a billing cycle). */
const OPTION_BASE = 'rd-card flex cursor-pointer items-center justify-between transition-all duration-200 motion-reduce:transition-none'

/** The chosen option: the brand-gradient hairline, the glow and a small lift. */
const SELECTED_OPTION = 'rd-gradient-border -translate-y-0.5 shadow-[var(--rd-glow)]'

/** An option not chosen: lifts and tints its edge on hover. */
const IDLE_OPTION = 'hover:-translate-y-0.5 hover:border-rd-accent-edge'

/** Props of Configure. */
interface Props {
  /** Whether the product is still being read. */
  pending: boolean
  /** Whether a product matches the address. */
  found: boolean
  /** Name of the product's family. */
  groupName: string
  /** Name of the product. */
  productName: string
  /** Leading prose of the product description; empty for bullet-only copy. */
  description: string
  /** Feature bullets of the description. */
  features: string[]
  /** Full icon name of the family, e.g. `mdi:server`; null when the family is unknown. */
  icon: string | null
  /** Accent colour of the family as a hex string; null when the family is unknown. */
  color: string | null
  /** The cycles the product is priced for. */
  cycles: PricingCycleOption[]
  /** The selected cycle. */
  selectedCycle: PricingCycle
  /** The selected cycle's name in the reader's language. */
  selectedCycleLabel: string
  /** The price for the selected cycle, formatted. */
  selectedPrice: string
  /** The setup fee, formatted. */
  setupFee: string
  /** The locations the client may choose from; empty when the product does not let them choose. */
  locations?: ProductLocation[]
  /** The chosen location's id, or null while none is chosen. */
  selectedLocation?: string | null
  /** Whether the product lets the client choose a location but the locations could not be read. */
  locationsUnavailable?: boolean
  /** Whether the product is a licence, which must be bound to the customer's server address. */
  requiresLicenceBinding?: boolean
  /** The IP address or host name typed for a licence product. */
  licenceBinding?: string
  /** Whether the product's platform creates a server only with an SSH public key, which the order must then carry. */
  requiresSshKey?: boolean
  /** The SSH public key typed for such a product. */
  sshPublicKey?: string
  /** Length of the free trial being started; null for an ordinary order. */
  trialDays?: number | null
  /** Whether the trial start request is in flight. */
  starting?: boolean
  /** The backend's sentence for a refused trial start; empty when none. */
  trialError?: string
  /** Whether the trial was refused for want of a confirmed email address. */
  needsVerifiedEmail?: boolean
}

/** The props. */
const props = withDefaults(defineProps<Props>(), {
  locations: () => [],
  selectedLocation: null,
  locationsUnavailable: false,
  requiresLicenceBinding: false,
  licenceBinding: '',
  requiresSshKey: false,
  sshPublicKey: '',
  trialDays: null,
  starting: false,
  trialError: '',
  needsVerifiedEmail: false,
})

/** Translates a key into the active locale. */
const { t } = useI18n()

/** Whether the typed SSH key is a public key the host would accept; a private key is never one. */
const sshKeyValid = computed(() => isEd25519PublicKey(props.sshPublicKey) && !looksLikePrivateKey(props.sshPublicKey))

/** The error line under the key field: shown once something is typed that is not a public key. */
const sshKeyError = computed(() =>
  props.sshPublicKey.trim() !== '' && !sshKeyValid.value ? t('configure.sshKey.invalid') : undefined)

/** The key as the summary shows it: its comment when it has one, else its algorithm; the long blob is never printed. */
const sshKeySummary = computed(() => suggestedLabel(props.sshPublicKey) || 'ssh-ed25519')

/** The chosen location's name, or empty while none is chosen. */
const selectedLocationName = computed(() =>
  props.locations.find((location) => location.id === props.selectedLocation)?.name ?? '')

/** Whether the order can go on: a location is chosen whenever the product asks for one, and a licence has its address. */
const canContinue = computed(() =>
  !props.locationsUnavailable
  && (props.locations.length === 0 || selectedLocationName.value !== '')
  && (!props.requiresLicenceBinding || props.licenceBinding.trim() !== '')
  && (!props.requiresSshKey || sshKeyValid.value))

/** Events of Configure. */
const emit = defineEmits<{
  /** The visitor chose another billing cycle. */
  'update:selectedCycle': [cycle: PricingCycle]
  /** The visitor chose a location. */
  'update:selectedLocation': [locationId: string]
  /** The visitor typed the address a licence is bound to. */
  'update:licenceBinding': [binding: string]
  /** The visitor typed the SSH public key the server is created with. */
  'update:sshPublicKey': [key: string]
  /** The visitor pressed Continue. */
  continue: []
}>()

/** Prefixes a path with the active language. */
const localePath = useLocalePath()
</script>
