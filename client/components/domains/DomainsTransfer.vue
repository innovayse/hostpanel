<template>
  <UiStack gap="none" class="rd-page pb-10 sm:pb-16" data-testid="domains-transfer">
    <CatalogRdHero
      :eyebrow="$t('rdCatalog.transfer.eyebrow')"
      :title="$t('domains.promoTransferTitle')"
      :accent="$t('domains.card.name')"
      :subtitle="$t('domains.promoTransferDesc')"
      testid="domains-transfer-hero"
    >
      <!-- Breadcrumb and the register / transfer switch -->
      <UiStack direction="row" wrap align="center" justify="between" gap="sm">
        <UiStack direction="row" align="center" gap="xs" class="text-sm">
          <UiLink :to="localePath(SITE_DOMAINS_PATH)" tone="muted" :underline="false" testid="domains-transfer-crumb">
            {{ $t('domains.card.name') }}
          </UiLink>
          <ChevronRight :size="14" :stroke-width="2" class="text-rd-faint" />
          <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="text-rd-text">{{ $t('domains.tabTransfer') }}</UiText>
        </UiStack>
        <UiStack direction="row" gap="xs" class="rounded-full border border-rd-line bg-rd-surface-2 p-1 max-sm:grid max-sm:w-full max-sm:grid-cols-2 max-sm:gap-2">
          <UiButton variant="bare" size="sm" pill icon="mdi:web" class="justify-center px-4 text-rd-muted hover:text-rd-text" :to="localePath(SITE_DOMAINS_PATH)" data-testid="domains-tab-register">
            {{ $t('domains.tabRegister') }}
          </UiButton>
          <UiButton variant="bare" size="sm" pill icon="mdi:swap-horizontal" class="rd-btn-brand justify-center px-4" aria-current="page" data-testid="domains-tab-transfer">
            {{ $t('domains.tabTransfer') }}
          </UiButton>
        </UiStack>
      </UiStack>
    </CatalogRdHero>

    <UiContainer class="mt-6 sm:mt-8">
      <UiGrid cols="1" gap="lg" class="lg:grid-cols-5">
        <!-- Transfer form -->
        <UiStack gap="none" class="lg:col-span-3">
          <UiCard tone="bare" padding="xl" class="rd-card rd-gradient-border rd-rise shadow-[var(--rd-shadow-3)] max-sm:p-4" data-testid="domains-transfer-form">
            <UiStack gap="md">
              <UiStack direction="row" align="center" gap="sm">
                <UiStack :as="UiStackTag.Span" direction="row" align="center" justify="center" gap="none" class="rd-btn-brand h-10 w-10 shrink-0 rounded-xl">
                  <ArrowLeftRight :size="18" :stroke-width="2" />
                </UiStack>
                <UiHeading :level="2" size="bare" class="font-display text-xl font-bold tracking-tight text-rd-text">{{ $t('domains.transferFormTitle') }}</UiHeading>
              </UiStack>
              <UiInput
                v-model="domain"
                :label="$t('domains.transferDomainLabel')"
                :placeholder="$t('domains.transferDomainPlaceholder')"
                testid="domains-transfer-domain"
              />
              <UiStack gap="none">
                <UiInput
                  v-model="epp"
                  :label="$t('domains.transferAuthLabel')"
                  :placeholder="$t('domains.transferEppPlaceholder')"
                  testid="domains-transfer-epp"
                />
                <UiStack direction="row" justify="end" gap="none" class="mt-1">
                  <UiTooltip>
                    <UiButton variant="ghost" size="sm" icon="mdi:help-circle-outline" data-testid="domains-transfer-help">
                      {{ $t('domains.transferAuthHelp') }}
                    </UiButton>
                    <template #content>
                      {{ $t('domains.transferAuthHelpText') }}
                    </template>
                  </UiTooltip>
                </UiStack>
              </UiStack>
              <UiButton
                variant="bare"
                size="lg"
                full-width
                icon="mdi:cart-plus"
                class="rd-btn-brand rounded-xl font-semibold max-sm:w-full"
                :disabled="!domain.trim()"
                data-testid="domains-transfer-submit"
                @click="emit('submit')"
              >
                {{ $t('hosting.addToCart') }}
              </UiButton>
              <UiStack direction="row" align="center" gap="xs" class="text-xs text-rd-muted">
                <Lock :size="12" :stroke-width="2" />
                <UiText :as="UiTextTag.Span" size="inherit" tone="inherit">{{ $t('domains.transferNote') }}</UiText>
              </UiStack>
            </UiStack>
          </UiCard>
        </UiStack>

        <!-- How a transfer goes -->
        <UiStack gap="md" class="lg:col-span-2">
          <UiText :as="UiTextTag.Span" size="inherit" tone="inherit" class="rd-eyebrow">{{ $t('rdCatalog.transfer.howTitle') }}</UiText>
          <UiStack
            v-for="(step, index) in steps"
            :key="step.key"
            direction="row"
            align="start"
            gap="md"
            class="rd-card rd-lift p-4 animate-reveal-up motion-reduce:animate-none"
            :class="revealDelay(150 + index * 100)"
            :data-testid="`domains-transfer-step-${step.key}`"
          >
            <UiStack :as="UiStackTag.Span" direction="row" align="center" justify="center" gap="none" class="h-9 w-9 shrink-0 rounded-full bg-rd-accent-soft font-display text-sm font-bold text-rd-accent">
              {{ index + 1 }}
            </UiStack>
            <UiStack gap="none">
              <UiText size="sm" weight="semibold" tone="inherit" class="text-rd-text">{{ $t(`rdCatalog.transfer.${step.key}Title`) }}</UiText>
              <UiText size="xs" tone="inherit" class="mt-0.5 leading-relaxed text-rd-muted">{{ $t(`rdCatalog.transfer.${step.key}Body`) }}</UiText>
            </UiStack>
          </UiStack>

          <!-- Back to registration -->
          <UiStack gap="none" align="start" class="rd-promo mt-2 p-4 sm:p-6" data-testid="domains-transfer-promo">
            <Globe :size="28" :stroke-width="1.5" class="mb-3 text-on-brand/70" />
            <UiHeading :level="2" size="bare" class="mb-1 font-display text-lg font-bold text-on-brand">{{ $t('domains.title') }} {{ $t('domains.titleHighlight') }}</UiHeading>
            <UiText size="sm" tone="inherit" class="mb-4 text-on-brand/75">{{ $t('domains.card.description') }}</UiText>
            <UiButton
              variant="bare"
              size="sm"
              icon="mdi:web"
              class="rounded-xl bg-on-brand px-4 font-semibold text-rd-promo-bg transition-transform hover:-translate-y-0.5"
              :to="localePath(SITE_DOMAINS_PATH)"
              data-testid="domains-transfer-search"
            >
              {{ $t('domains.search') }} {{ $t('domains.card.name') }}
            </UiButton>
          </UiStack>
        </UiStack>
      </UiGrid>
    </UiContainer>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * The domain-transfer screen: the redesigned storefront hero with the register / transfer switch, the transfer form
 * (domain name, authorization code, the help tooltip) beside three "how it works" steps, and a promo card that leads
 * back to registering a new domain.
 *
 * Presentational: the two fields are `v-model`s and the Add-to-Cart button only reports `submit`; the page decides
 * what a transfer request does.
 */
import { ArrowLeftRight, ChevronRight, Globe, Lock } from 'lucide-vue-next'
import CatalogRdHero from '~/components/catalog/RdHero.vue'
import { SITE_DOMAINS_PATH } from '~/constants/siteRoutes'
import { revealDelay } from '~/utils/reveal'
import { UiStackTag, UiTextTag } from '~/utils/ui/enums'

/** The domain name to transfer. */
const domain = defineModel<string>('domain', { required: true })

/** The authorization (EPP) code of the domain. */
const epp = defineModel<string>('epp', { required: true })

/** Events of DomainsTransfer. */
const emit = defineEmits<{
  /** The visitor asked to start the transfer. */
  submit: []
}>()

/** Prefixes a path with the active language. */
const localePath = useLocalePath()

/** The three steps of a transfer, each reading `rdCatalog.transfer.<key>Title` / `<key>Body`. */
const steps = [{ key: 'unlock' }, { key: 'code' }, { key: 'confirm' }] as const
</script>
