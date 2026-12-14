<template>
  <UiBlock class="rd-promo p-4 sm:p-6" data-testid="dashboard-register-domain">
    <UiBlock as="span" class="mb-3 inline-flex h-6 items-center gap-1.5 rounded-full bg-on-brand/15 px-2.5 text-xs font-semibold text-on-brand">
      <Sparkles :size="13" :stroke-width="2" aria-hidden="true" />
      {{ $t('rdShell.dashboard.promo.eyebrow') }}
    </UiBlock>
    <UiText :as="UiTextTag.H2" size="inherit" tone="inherit" weight="semibold" class="font-display text-xl tracking-tight text-on-brand">
      {{ $t('rdShell.dashboard.promo.title') }}
    </UiText>
    <UiText :as="UiTextTag.P" size="sm" tone="inherit" class="mb-4 mt-2 text-on-brand/80">{{ $t('rdShell.dashboard.promo.body') }}</UiText>

    <UiGlassSearch
      v-model="query"
      :icon="Globe"
      :label="$t('client.dashboard.registerDomain')"
      :placeholder="$t('client.dashboard.domainPlaceholder')"
      :submit-label="$t('client.dashboard.registerBtn')"
      class="mb-3"
      testid="dashboard-promo-search"
      @submit="search"
    />
    <UiText :as="UiTextTag.P" size="xs" tone="inherit" class="flex items-center gap-2 text-on-brand/70">
      <UiBlock as="span" class="rd-typing text-on-brand" aria-hidden="true"><i /><i /><i /></UiBlock>
      {{ $t('rdShell.dashboard.promo.live') }}
    </UiText>
  </UiBlock>
</template>

<script setup lang="ts">
/**
 * The dashboard's brand promo: a deep card with two coloured glows and a fading dot pattern, inviting the next domain,
 * with a frosted search field that carries the typed name on to the public domain search.
 */
import { Globe, Sparkles } from 'lucide-vue-next'
import { DOMAIN_SEARCH_QUERY_PARAM } from '~/constants/domainSearchQuery'
import { SITE_DOMAINS_PATH } from '~/constants/siteRoutes'
import { UiTextTag } from '~/utils/ui/enums'

/** Builds a path in the active language. */
const localePath = useLocalePath()

/** The domain name as typed. */
const query = ref('')

/**
 * Opens the public domain search, prefilled with the typed name.
 *
 * @param name - The trimmed name; empty opens the search page itself.
 * @returns Nothing.
 */
const search = (name: string): void => {
  const path = localePath(SITE_DOMAINS_PATH)
  navigateTo(name ? `${path}?${DOMAIN_SEARCH_QUERY_PARAM}=${encodeURIComponent(name)}` : path)
}
</script>
