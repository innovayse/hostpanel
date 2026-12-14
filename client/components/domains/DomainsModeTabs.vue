<template>
  <UiStack
    :as="UiStackTag.Nav"
    direction="row"
    gap="xs"
    :aria-label="$t('domains.card.name')"
    class="w-fit rounded-full border border-rd-line bg-rd-surface-2 p-1 max-sm:grid max-sm:w-full max-sm:grid-cols-2"
    data-testid="domains-mode-tabs"
  >
    <UiButton
      v-for="tab in tabs"
      :key="tab.mode"
      variant="bare"
      size="sm"
      pill
      :to="localePath(tab.path)"
      :aria-current="tab.mode === active ? 'page' : undefined"
      :class="['justify-center gap-2 px-4', tab.mode === active ? 'rd-btn-brand' : 'text-rd-muted hover:text-rd-text']"
      :data-testid="`${testidPrefix}-${tab.mode}`"
    >
      <component :is="tab.icon" :size="16" :stroke-width="2" aria-hidden="true" />
      {{ $t(tab.labelKey) }}
    </UiButton>
  </UiStack>
</template>

<script setup lang="ts">
/**
 * DomainsModeTabs: the Register / Transfer switch shared by the domains page and the transfer page.
 *
 * Both modes are separate pages, so each tab is a link; the current one is filled with the brand gradient
 * and marked `aria-current="page"`. One component keeps the two pages' switch identical.
 */
import type { Component } from 'vue'
import { ArrowLeftRight, Globe } from 'lucide-vue-next'
import { SITE_DOMAINS_PATH, SITE_DOMAINS_TRANSFER_PATH } from '~/constants/siteRoutes'
import { UiStackTag } from '~/utils/ui/enums'

/** The two domain modes, one page each. */
type DomainMode = 'register' | 'transfer'

/** Props of DomainsModeTabs. */
interface Props {
  /** The mode of the page showing the switch. */
  active: DomainMode
  /** Prefix of each tab's `data-testid`, followed by `-register` / `-transfer`. */
  testidPrefix?: string
}

withDefaults(defineProps<Props>(), { testidPrefix: 'domains-tab' })

/** Prefixes a path with the active locale. */
const localePath = useLocalePath()

/** One tab of the switch. */
interface ModeTab {
  /** The mode it opens. */
  mode: DomainMode
  /** The page of that mode. */
  path: string
  /** Translation key of its label. */
  labelKey: string
  /** Its icon. */
  icon: Component
}

/** The tabs in display order. */
const tabs: readonly ModeTab[] = [
  { mode: 'register', path: SITE_DOMAINS_PATH, labelKey: 'domains.tabRegister', icon: Globe },
  { mode: 'transfer', path: SITE_DOMAINS_TRANSFER_PATH, labelKey: 'domains.tabTransfer', icon: ArrowLeftRight },
]
</script>
