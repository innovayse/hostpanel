<template>
  <UiStack :gap="UiGap.None" class="bg-ui-page py-10 md:py-16" :class="ACCENT_CLASSIC_SCOPE_CLASS" data-testid="configure">
    <UiContainer class="w-full">
      <UiLink :to="localePath(SITE_PRODUCTS_PATH)" :tone="UiLinkTone.Muted" :underline="false" class="inline-flex items-center gap-2 text-sm mb-8" testid="configure-back">
        <ArrowLeft :size="16" :stroke-width="2" />
        {{ $t('common.backToProducts') }}
      </UiLink>

      <!-- Loading -->
      <UiAsideLayout v-if="pending" data-testid="configure-loading">
        <template #main>
          <UiStack :gap="UiGap.Md">
            <UiSkeleton :shape="UiSkeletonShape.Block" :width="UiSkeletonWidth.Heading" class="h-8" />
            <UiSkeleton :shape="UiSkeletonShape.Block" class="h-4" />
            <UiSkeleton :shape="UiSkeletonShape.Block" :width="UiSkeletonWidth.ThreeQuarters" class="h-4" />
            <UiSkeleton :shape="UiSkeletonShape.Block" class="h-48 mt-6" />
          </UiStack>
        </template>
        <template #aside>
          <UiSkeleton :shape="UiSkeletonShape.Block" class="h-80" />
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
            <UiStack :gap="UiGap.None">
              <UiStack :direction="UiDirection.Row" :align="UiCrossAlign.Center" :gap="UiGap.Md" class="mb-4">
                <UiAccent v-if="icon && color" :color="color">
                  <UiAccentTile :icon="icon" />
                </UiAccent>
                <UiStack :gap="UiGap.None">
                  <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Muted" class="uppercase tracking-widest mb-1">{{ groupName }}</UiText>
                  <UiHeading :level="UiHeadingLevel.H1" class="text-2xl md:text-3xl" data-testid="configure-product-name">{{ productName }}</UiHeading>
                </UiStack>
              </UiStack>
              <UiText v-if="description" :tone="UiTextTone.Muted" class="leading-relaxed">
                <UiText :as="UiTextTag.Span" :weight="UiTextWeight.Bold" :size="UiTextSize.Inherit">{{ productName }}</UiText> {{ description }}
              </UiText>
            </UiStack>

            <!-- Features -->
            <UiCard v-if="features.length > 0" data-testid="configure-features">
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Label" class="mb-4 tracking-widest">{{ $t('configure.includedFeatures') }}</UiHeading>
              <UiList :list-style="UiListStyle.Plain">
                <UiListItem v-for="feature in features" :key="feature" class="flex items-center gap-2 text-sm">
                  <CheckCircle :size="15" :stroke-width="2" class="text-status-cyan flex-shrink-0 [.tpl-classic_&]:text-classic-brand" />
                  {{ feature }}
                </UiListItem>
              </UiList>
            </UiCard>

            <!-- Location: only for a product that lets the client choose one -->
            <UiStack v-if="locationsUnavailable || locations.length > 0" :gap="UiGap.None" data-testid="configure-locations">
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Label" class="mb-3 tracking-widest">{{ $t('configure.chooseLocation') }}</UiHeading>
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
                  :padding="UiCardPadding.Sm"
                  :class="[selectedLocation === location.id ? 'ring-2 ring-status-cyan/60 [.tpl-classic_&]:ring-1 [.tpl-classic_&]:ring-classic-brand [.tpl-classic_&]:border-classic-brand' : '', 'flex items-center justify-between cursor-pointer transition-all duration-200']"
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
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Label" class="mb-3 tracking-widest">{{ $t('configure.licenceBinding.title') }}</UiHeading>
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
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Label" class="mb-3 tracking-widest">{{ $t('configure.sshKey.title') }}</UiHeading>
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
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Label" class="mb-3 tracking-widest">{{ $t('configure.chooseBillingCycle') }}</UiHeading>
              <UiStack :gap="UiGap.Xs">
                <UiCard
                  v-for="option in cycles"
                  :key="option.cycle"
                  :padding="UiCardPadding.Sm"
                  :class="[selectedCycle === option.cycle ? 'ring-2 ring-status-cyan/60 [.tpl-classic_&]:ring-1 [.tpl-classic_&]:ring-classic-brand [.tpl-classic_&]:border-classic-brand' : '', 'flex items-center justify-between cursor-pointer transition-all duration-200']"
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
                  <UiText :as="UiTextTag.Span" :weight="UiTextWeight.Bold">{{ option.price }}</UiText>
                </UiCard>
              </UiStack>
            </UiStack>
          </UiStack>
        </template>

        <!-- Order summary -->
        <template #aside>
          <UiCard :padding="UiCardPadding.None" class="overflow-hidden" data-testid="configure-summary">
            <UiStack :gap="UiGap.None" class="px-6 py-4 bg-surface-field border-b border-border [.tpl-classic_&]:border-classic-border [.tpl-classic_&]:bg-classic-surface-2">
              <UiHeading :level="UiHeadingLevel.H2" :size="UiHeadingSize.Subsection">{{ $t('configure.orderSummary') }}</UiHeading>
            </UiStack>

            <UiStack :gap="UiGap.Md" class="p-6">
              <UiStack :gap="UiGap.None">
                <UiText :weight="UiTextWeight.Semibold">{{ productName }}</UiText>
                <UiText :size="UiTextSize.Sm" :tone="UiTextTone.Muted" class="italic">{{ groupName }}</UiText>
              </UiStack>

              <UiStack :gap="UiGap.Xs" class="pt-2 border-t border-border">
                <template v-if="trialDays === null">
                  <UiKeyValue :label="productName" :value="selectedPrice" />
                  <UiKeyValue :label="$t('configure.setupFees')" :value="setupFee" />
                  <UiKeyValue :label="selectedCycleLabel" :value="selectedPrice" />
                </template>
                <UiKeyValue v-if="requiresLicenceBinding && licenceBinding.trim() !== ''" :label="$t('configure.licenceBinding.summary')" :value="licenceBinding.trim()" data-testid="configure-summary-licence" />
                <UiKeyValue v-if="requiresSshKey && sshKeyValid" :label="$t('configure.sshKey.summary')" :value="sshKeySummary" data-testid="configure-summary-ssh-key" />
                <UiKeyValue v-if="selectedLocationName" :label="$t('configure.location')" :value="selectedLocationName" data-testid="configure-summary-location" />
              </UiStack>

              <UiStack v-if="trialDays !== null" :gap="UiGap.None" class="pt-3 border-t border-border">
                <UiText :weight="UiTextWeight.Bold" data-testid="configure-trial-length">{{ $t('trial.length', { days: trialDays }) }}</UiText>
                <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Muted">{{ $t('trial.nothingDue') }}</UiText>
              </UiStack>

              <UiStack v-else :gap="UiGap.None" class="pt-3 border-t border-border">
                <UiText :as="UiTextTag.Span" :size="UiTextSize.Inherit" :weight="UiTextWeight.Bold" class="text-2xl" data-testid="configure-total">{{ selectedPrice }}</UiText>
                <UiText :size="UiTextSize.Xs" :tone="UiTextTone.Muted" class="text-right mt-0.5">{{ $t('configure.totalDueToday') }}</UiText>
              </UiStack>

              <ClientVerifyEmailBanner v-if="needsVerifiedEmail" />
              <UiAlert v-if="trialError" :variant="UiAlertVariant.Error" :title="trialError" data-testid="configure-trial-error" />

              <UiButton
                :variant="UiButtonVariant.Primary"
                :size="UiSize.Lg"
                full-width
                :disabled="!canContinue"
                :loading="starting"
                :data-testid="trialDays === null ? 'configure-continue' : 'configure-start-trial'"
                @click="emit('continue')"
              >
                {{ trialDays === null ? $t('common.continue') : $t('trial.cta') }}
                <ArrowRight :size="18" :stroke-width="2.5" class="ml-2" />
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
import { UiAlertVariant, UiButtonVariant, UiCardPadding, UiCrossAlign, UiDirection, UiGap, UiHeadingLevel, UiHeadingSize, UiLinkTone, UiListStyle, UiSize, UiSkeletonShape, UiSkeletonWidth, UiTextSize, UiTextTag, UiTextTone, UiTextWeight } from '~/utils/ui/enums'
import { AlertCircle, ArrowLeft, ArrowRight, CheckCircle, HelpCircle } from 'lucide-vue-next'
import type { PricingCycle } from '~/types/pricingcycle'
import type { PricingCycleOption } from '~/types/pricingcycleoption'
import type { ProductLocation } from '~/types/productlocation'
import { isEd25519PublicKey, looksLikePrivateKey, suggestedLabel } from '~/utils/sshKey'
import { SITE_CONTACT_PATH, SITE_PRODUCTS_PATH } from '~/constants/siteRoutes'
import { ACCENT_CLASSIC_SCOPE_CLASS } from '~/utils/ui/accent'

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
